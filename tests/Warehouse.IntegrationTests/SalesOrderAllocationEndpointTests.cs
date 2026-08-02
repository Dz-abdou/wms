using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Warehouse.Application.Sales;
using Warehouse.Domain.Currencies;
using Warehouse.Domain.Customers;
using Warehouse.Domain.Inventory;
using Warehouse.Domain.Products;
using Warehouse.Infrastructure.Persistence;
using WarehouseEntity = Warehouse.Domain.Warehouses.Warehouse;

namespace Warehouse.IntegrationTests;

[Collection(ProductApiCollection.Name)]
public sealed class SalesOrderAllocationEndpointTests(ProductApiFixture fixture)
{
    [Fact]
    public async Task Partial_allocation_reserves_stock_and_cancellation_releases_it()
    {
        var source = await SeedAsync(5m);
        var created = await CreateOrderAsync(source, 7m);
        var submitted = await PatchVersionAsync(created.Id, "submit", created.Version);
        var allocated = await PatchVersionAsync(submitted.Id, "allocate", submitted.Version);

        Assert.Equal(Warehouse.Domain.Sales.SalesOrderStatus.PartiallyAllocated, allocated.Status);
        var line = Assert.Single(allocated.Lines);
        Assert.Equal(5m, line.ReservedQuantityInBase);
        Assert.Equal(2m, line.RemainingQuantityInBase);

        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
            var reservation = await db.InventoryReservations.SingleAsync(item => item.SalesOrderId == allocated.Id);
            Assert.Equal(InventoryReservationStatus.Active, reservation.Status);
            Assert.Equal(5m, reservation.QuantityInBaseUnit);
            Assert.Equal(5m, await db.InventoryBalances.Where(item => item.ProductId == source.ProductId && item.WarehouseId == source.WarehouseId).Select(item => item.Quantity).SingleAsync());
            Assert.False(await db.InventoryMovements.AnyAsync(item => item.ProductId == source.ProductId));
        }

        var cancelledResponse = await fixture.Client.PatchAsJsonAsync($"/api/sales-orders/{allocated.Id}/cancel", new { version = allocated.Version, reason = "Customer cancelled" });
        cancelledResponse.EnsureSuccessStatusCode();
        var cancelled = await cancelledResponse.Content.ReadFromJsonAsync<SalesOrderResponse>();
        Assert.NotNull(cancelled);
        Assert.Equal(Warehouse.Domain.Sales.SalesOrderStatus.Cancelled, cancelled.Status);
        Assert.Equal(0m, Assert.Single(cancelled.Lines).ReservedQuantityInBase);

        using var finalScope = fixture.Factory.Services.CreateScope();
        var finalDb = finalScope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
        Assert.Equal(InventoryReservationStatus.Released, await finalDb.InventoryReservations.Where(item => item.SalesOrderId == allocated.Id).Select(item => item.Status).SingleAsync());
        Assert.False(await finalDb.InventoryMovements.AnyAsync(item => item.ProductId == source.ProductId));
    }

    private async Task<SeededSalesSource> SeedAsync(decimal onHandQuantity)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
        var now = DateTime.UtcNow;
        var currency = await db.Currencies.FirstOrDefaultAsync(item => item.IsActive)
            ?? Currency.Create("DZD", "Algerian dinar", "DA", 2, true, now);
        if (db.Entry(currency).State == EntityState.Detached) db.Currencies.Add(currency);
        var customer = Customer.Create($"CUS-{Guid.NewGuid():N}"[..16], "Allocation customer", null, currency.Code, null, null, now);
        var address = CustomerAddress.Create(customer.Id, "Main", "1 Main Street", null, "Algiers", null, "DZ", true, false, null, now);
        var warehouse = WarehouseEntity.Create($"AL-{Guid.NewGuid():N}"[..14], "Allocation warehouse", null, now);
        var product = Product.Create($"AL-{Guid.NewGuid():N}"[..14], "Allocation product", null, now);
        var balance = InventoryBalance.Create(product.Id, warehouse.Id, now);
        balance.ApplyAdjustment(onHandQuantity, now);
        db.AddRange(customer, address, warehouse, product, balance);
        await db.SaveChangesAsync();
        return new SeededSalesSource(customer.Id, address.Id, warehouse.Id, product.Id, currency.Code);
    }

    private async Task<SalesOrderResponse> CreateOrderAsync(SeededSalesSource source, decimal quantity)
    {
        var response = await fixture.Client.PostAsJsonAsync("/api/sales-orders", new
        {
            customerId = source.CustomerId,
            shippingAddressId = source.AddressId,
            fulfillmentWarehouseId = source.WarehouseId,
            currencyCode = source.CurrencyCode,
            orderDate = DateOnly.FromDateTime(DateTime.UtcNow),
            lines = new[] { new { productId = source.ProductId, unitOfMeasure = "EA", quantity } }
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SalesOrderResponse>())!;
    }

    private async Task<SalesOrderResponse> PatchVersionAsync(Guid id, string action, int version)
    {
        var response = await fixture.Client.PatchAsJsonAsync($"/api/sales-orders/{id}/{action}", new { version });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SalesOrderResponse>())!;
    }

    private sealed record SeededSalesSource(Guid CustomerId, Guid AddressId, Guid WarehouseId, Guid ProductId, string CurrencyCode);
}
