using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Warehouse.Application.Common.Errors;
using Warehouse.Application.Inventory;
using Warehouse.Application.Sales;
using Warehouse.Domain.Currencies;
using Warehouse.Domain.Customers;
using Warehouse.Domain.Inventory;
using Warehouse.Domain.Products;
using Warehouse.Domain.Sales;
using Warehouse.Infrastructure.Persistence;
using WarehouseEntity = Warehouse.Domain.Warehouses.Warehouse;

namespace Warehouse.IntegrationTests;

[Collection(ProductApiCollection.Name)]
public sealed class LotTraceabilityEndpointTests(ProductApiFixture fixture)
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task Allocation_reserves_lots_in_expiry_order_and_skips_expired_lots()
    {
        var source = await SeedAsync(
            new SeededLot("EXPIRED", Today.AddDays(-1), 10m),
            new SeededLot("LATE", Today.AddDays(60), 5m),
            new SeededLot("EARLY", Today.AddDays(10), 3m));
        var created = await CreateOrderAsync(source, 6m);
        var submitted = await PatchVersionAsync(created.Id, "submit", created.Version);

        var allocated = await PatchVersionAsync(submitted.Id, "allocate", submitted.Version);

        Assert.Equal(SalesOrderStatus.Allocated, allocated.Status);
        var line = Assert.Single(allocated.Lines);
        Assert.Equal(6m, line.ReservedQuantityInBase);
        Assert.Collection(
            line.Allocations,
            early =>
            {
                Assert.Equal("EARLY", early.LotNumber);
                Assert.Equal(Today.AddDays(10), early.LotExpiresOn);
                Assert.Equal(3m, early.QuantityInBase);
            },
            late =>
            {
                Assert.Equal("LATE", late.LotNumber);
                Assert.Equal(3m, late.QuantityInBase);
            });

        var detail = await fixture.Client.GetFromJsonAsync<SalesOrderResponse>($"/api/sales-orders/{allocated.Id}");
        Assert.Equal(
            ["EARLY", "LATE"],
            Assert.Single(detail!.Lines).Allocations.Select(allocation => allocation.LotNumber));

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
        var expiredLotId = source.LotIds["EXPIRED"];
        Assert.False(await db.InventoryReservations.AnyAsync(item => item.LotId == expiredLotId));
    }

    [Fact]
    public async Task Released_lot_allocation_can_be_allocated_again()
    {
        var source = await SeedAsync(new SeededLot("LOT-A", Today.AddDays(30), 5m));
        var created = await CreateOrderAsync(source, 5m);
        var submitted = await PatchVersionAsync(created.Id, "submit", created.Version);
        var allocated = await PatchVersionAsync(submitted.Id, "allocate", submitted.Version);
        var deallocated = await PatchVersionAsync(allocated.Id, "deallocate", allocated.Version);

        var reallocated = await PatchVersionAsync(deallocated.Id, "allocate", deallocated.Version);

        Assert.Equal(SalesOrderStatus.Allocated, reallocated.Status);
        var allocation = Assert.Single(Assert.Single(reallocated.Lines).Allocations);
        Assert.Equal("LOT-A", allocation.LotNumber);
        Assert.Equal(5m, allocation.QuantityInBase);

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
        var reservation = await db.InventoryReservations.SingleAsync(item => item.SalesOrderId == reallocated.Id);
        Assert.Equal(InventoryReservationStatus.Active, reservation.Status);
        Assert.Equal(source.LotIds["LOT-A"], reservation.LotId);
    }

    [Fact]
    public async Task Inbound_adjustment_of_a_lot_controlled_product_requires_a_lot()
    {
        var source = await SeedAsync();

        var response = await fixture.Client.PostAsJsonAsync("/api/inventory/adjustments", new
        {
            reason = InventoryAdjustmentReason.FoundStock,
            lines = new[]
            {
                new
                {
                    productId = source.ProductId,
                    warehouseId = source.WarehouseId,
                    quantity = 5m,
                    direction = InventoryAdjustmentDirection.Increase,
                    unitOfMeasure = "EA"
                }
            }
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblem>();
        Assert.Equal(ApiErrorCodes.InventoryLotRequired, problem!.Code);

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
        Assert.False(await db.InventoryMovements.AnyAsync(item => item.ProductId == source.ProductId));
    }

    private async Task<SeededLotSource> SeedAsync(params SeededLot[] lots)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
        var now = DateTime.UtcNow;
        var currency = await db.Currencies.FirstOrDefaultAsync(item => item.IsActive)
            ?? Currency.Create("DZD", "Algerian dinar", "DA", 2, true, now);
        if (db.Entry(currency).State == EntityState.Detached) db.Currencies.Add(currency);
        var customer = Customer.Create($"CUS-{Guid.NewGuid():N}"[..16], "Lot customer", null, currency.Code, null, null, now);
        var address = CustomerAddress.Create(customer.Id, "Main", "1 Main Street", null, "Algiers", null, "DZ", true, false, null, now);
        var warehouse = WarehouseEntity.Create($"LT-{Guid.NewGuid():N}"[..14], "Lot warehouse", null, now);
        var product = Product.Create(
            $"LT-{Guid.NewGuid():N}"[..14],
            "Lot product",
            null,
            "EA",
            [],
            null,
            now,
            lotControlMode: LotControlMode.LotAndExpiry);
        db.AddRange(customer, address, warehouse, product);

        var lotIds = new Dictionary<string, Guid>();
        foreach (var seeded in lots)
        {
            var lot = InventoryLot.Create(product.Id, seeded.Number, seeded.ExpiresOn, now);
            var balance = InventoryBalance.Create(product.Id, warehouse.Id, lot.Id, now);
            balance.ApplyAdjustment(seeded.Quantity, now);
            db.AddRange(lot, balance);
            lotIds[seeded.Number] = lot.Id;
        }

        await db.SaveChangesAsync();
        return new SeededLotSource(customer.Id, address.Id, warehouse.Id, product.Id, currency.Code, lotIds);
    }

    private async Task<SalesOrderResponse> CreateOrderAsync(SeededLotSource source, decimal quantity)
    {
        var response = await fixture.Client.PostAsJsonAsync("/api/sales-orders", new
        {
            customerId = source.CustomerId,
            shippingAddressId = source.AddressId,
            fulfillmentWarehouseId = source.WarehouseId,
            currencyCode = source.CurrencyCode,
            orderDate = Today,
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

    private sealed record SeededLot(string Number, DateOnly? ExpiresOn, decimal Quantity);

    private sealed record SeededLotSource(
        Guid CustomerId,
        Guid AddressId,
        Guid WarehouseId,
        Guid ProductId,
        string CurrencyCode,
        IReadOnlyDictionary<string, Guid> LotIds);

    private sealed record ValidationProblem(string? Code);
}
