using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Warehouse.Application.Common.Models;
using Warehouse.Application.Inventory;
using Warehouse.Application.Sales;
using Warehouse.Domain.Currencies;
using Warehouse.Domain.Customers;
using Warehouse.Domain.Inventory;
using Warehouse.Domain.Products;
using Warehouse.Infrastructure.Persistence;
using WarehouseEntity = Warehouse.Domain.Warehouses.Warehouse;

namespace Warehouse.IntegrationTests;

[Collection(ProductApiCollection.Name)]
public sealed class InventoryStockConsultationEndpointTests(ProductApiFixture fixture)
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task Product_view_totals_lots_and_excludes_expired_stock_from_available()
    {
        var source = await SeedWithReservationAsync();

        var overview = await GetOverviewAsync($"view=Product&warehouseId={source.WarehouseId}&productId={source.ProductId}");

        var item = Assert.Single(overview.Items);
        Assert.Equal(19m, item.Quantity);
        Assert.Equal(10m, item.ExpiredQuantity);
        Assert.Equal(2m, item.ReservedQuantity);
        Assert.Equal(7m, item.AvailableQuantity);
        Assert.Equal(3, item.LotCount);
        Assert.Null(item.LotId);
        Assert.Null(item.ExpiryStatus);
    }

    [Fact]
    public async Task Lot_view_shows_expiry_and_zero_availability_for_expired_lots()
    {
        var source = await SeedWithReservationAsync();

        var overview = await GetOverviewAsync($"view=Lot&warehouseId={source.WarehouseId}&productId={source.ProductId}");

        Assert.Collection(
            overview.Items,
            expired =>
            {
                Assert.Equal(source.Lots["EXPIRED"], expired.LotNumber);
                Assert.Equal(Today.AddDays(-1), expired.LotExpiresOn);
                Assert.Equal(InventoryExpiryStatus.Expired, expired.ExpiryStatus);
                Assert.Equal(10m, expired.Quantity);
                Assert.Equal(10m, expired.ExpiredQuantity);
                Assert.Equal(0m, expired.AvailableQuantity);
            },
            soon =>
            {
                Assert.Equal(source.Lots["SOON"], soon.LotNumber);
                Assert.Equal(InventoryExpiryStatus.ExpiringSoon, soon.ExpiryStatus);
                Assert.Equal(2m, soon.ReservedQuantity);
                Assert.Equal(2m, soon.AvailableQuantity);
            },
            later =>
            {
                Assert.Equal(source.Lots["LATER"], later.LotNumber);
                Assert.Equal(InventoryExpiryStatus.Valid, later.ExpiryStatus);
                Assert.Equal(5m, later.AvailableQuantity);
            });
    }

    [Fact]
    public async Task Lot_view_filters_by_lot_number_and_expiry_status()
    {
        var source = await SeedWithReservationAsync();
        var scope = $"view=Lot&warehouseId={source.WarehouseId}";

        var bySearch = await GetOverviewAsync($"{scope}&search={source.Lots["LATER"]}");
        Assert.Equal(source.Lots["LATER"], Assert.Single(bySearch.Items).LotNumber);

        var expired = await GetOverviewAsync($"{scope}&expiryStatus=Expired");
        Assert.Equal(source.Lots["EXPIRED"], Assert.Single(expired.Items).LotNumber);

        var productView = await GetOverviewAsync(
            $"view=Product&warehouseId={source.WarehouseId}&search={source.Lots["LATER"]}");
        Assert.Empty(productView.Items);
    }

    [Fact]
    public async Task Sales_availability_excludes_expired_lots()
    {
        var source = await SeedWithReservationAsync();

        var availability = await fixture.Client.GetFromJsonAsync<List<SalesOrderAvailabilityResponse>>(
            $"/api/sales-orders/availability?fulfillmentWarehouseId={source.WarehouseId}&productIds={source.ProductId}");

        Assert.Equal(7m, Assert.Single(availability!).AvailableQuantityInBase);
    }

    private async Task<PagedResult<InventoryOverviewItemResponse>> GetOverviewAsync(string query) =>
        (await fixture.Client.GetFromJsonAsync<PagedResult<InventoryOverviewItemResponse>>(
            $"/api/inventory/overview?page=1&pageSize=20&{query}"))!;

    /// <summary>
    /// Seeds an expired lot of 10, a lot of 4 expiring within the warning window, and a later lot of 5,
    /// then allocates a sales order of 2, which FEFO reserves from the expiring-soon lot.
    /// </summary>
    private async Task<SeededStock> SeedWithReservationAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var lots = new Dictionary<string, string>
        {
            ["EXPIRED"] = $"EXP-{suffix}",
            ["SOON"] = $"SOON-{suffix}",
            ["LATER"] = $"LATER-{suffix}"
        };

        Guid customerId, addressId, warehouseId, productId;
        string currencyCode;
        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
            var now = DateTime.UtcNow;
            var currency = await db.Currencies.FirstOrDefaultAsync(item => item.IsActive)
                ?? Currency.Create("DZD", "Algerian dinar", "DA", 2, true, now);
            if (db.Entry(currency).State == EntityState.Detached) db.Currencies.Add(currency);
            var customer = Customer.Create($"CUS-{Guid.NewGuid():N}"[..16], "Stock customer", null, currency.Code, null, null, now);
            var address = CustomerAddress.Create(customer.Id, "Main", "1 Main Street", null, "Algiers", null, "DZ", true, false, null, now);
            var warehouse = WarehouseEntity.Create($"SC-{Guid.NewGuid():N}"[..14], "Stock warehouse", null, now);
            var product = Product.Create(
                $"SC-{Guid.NewGuid():N}"[..14],
                "Stock product",
                null,
                "EA",
                [],
                null,
                now,
                lotControlMode: LotControlMode.LotAndExpiry);
            db.AddRange(customer, address, warehouse, product);
            AddLot(db, product.Id, warehouse.Id, lots["EXPIRED"], Today.AddDays(-1), 10m, now);
            AddLot(db, product.Id, warehouse.Id, lots["SOON"], Today.AddDays(10), 4m, now);
            AddLot(db, product.Id, warehouse.Id, lots["LATER"], Today.AddDays(90), 5m, now);
            await db.SaveChangesAsync();
            (customerId, addressId, warehouseId, productId, currencyCode) =
                (customer.Id, address.Id, warehouse.Id, product.Id, currency.Code);
        }

        var created = await fixture.Client.PostAsJsonAsync("/api/sales-orders", new
        {
            customerId,
            shippingAddressId = addressId,
            fulfillmentWarehouseId = warehouseId,
            currencyCode,
            orderDate = Today,
            lines = new[] { new { productId, unitOfMeasure = "EA", quantity = 2m } }
        });
        created.EnsureSuccessStatusCode();
        var order = (await created.Content.ReadFromJsonAsync<SalesOrderResponse>())!;
        var submitted = await PatchVersionAsync(order.Id, "submit", order.Version);
        await PatchVersionAsync(submitted.Id, "allocate", submitted.Version);

        return new SeededStock(warehouseId, productId, lots);
    }

    private static void AddLot(
        WarehouseDbContext db,
        Guid productId,
        Guid warehouseId,
        string number,
        DateOnly expiresOn,
        decimal quantity,
        DateTime now)
    {
        var lot = InventoryLot.Create(productId, number, expiresOn, now);
        var balance = InventoryBalance.Create(productId, warehouseId, lot.Id, now);
        balance.ApplyAdjustment(quantity, now);
        db.AddRange(lot, balance);
    }

    private async Task<SalesOrderResponse> PatchVersionAsync(Guid id, string action, int version)
    {
        var response = await fixture.Client.PatchAsJsonAsync($"/api/sales-orders/{id}/{action}", new { version });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SalesOrderResponse>())!;
    }

    private sealed record SeededStock(Guid WarehouseId, Guid ProductId, IReadOnlyDictionary<string, string> Lots);
}
