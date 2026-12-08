using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Warehouse.Application.Common.Errors;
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

    [Fact]
    public async Task Outbound_adjustment_cannot_consume_stock_reserved_for_a_sales_order()
    {
        var source = await SeedAsync(5m);
        var created = await CreateOrderAsync(source, 5m);
        var submitted = await PatchVersionAsync(created.Id, "submit", created.Version);
        await PatchVersionAsync(submitted.Id, "allocate", submitted.Version);

        var adjustmentResponse = await fixture.Client.PostAsJsonAsync("/api/inventory/adjustments", new
        {
            reason = InventoryAdjustmentReason.StockCorrection,
            lines = new[]
            {
                new
                {
                    productId = source.ProductId,
                    warehouseId = source.WarehouseId,
                    quantity = 5m,
                    direction = InventoryAdjustmentDirection.Decrease,
                    unitOfMeasure = "EA"
                }
            }
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, adjustmentResponse.StatusCode);
        var problem = await adjustmentResponse.Content.ReadFromJsonAsync<InventoryValidationProblem>();
        Assert.NotNull(problem);
        Assert.Equal(ApiErrorCodes.InventoryInsufficientStock, problem.Code);
        Assert.Equal(
            ApiErrorCodes.InventoryInsufficientStock,
            Assert.Single(problem.ErrorCodes!["Lines[0].Quantity"]));

        var overview = await fixture.Client.GetFromJsonAsync<PagedResult<InventoryOverviewItemResponse>>(
            $"/api/inventory/overview?warehouseId={source.WarehouseId}");
        var overviewItem = Assert.Single(overview!.Items.Where(item => item.ProductId == source.ProductId));
        Assert.Equal(5m, overviewItem.Quantity);
        Assert.Equal(5m, overviewItem.ReservedQuantity);
        Assert.Equal(0m, overviewItem.AvailableQuantity);

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
        Assert.Equal(
            5m,
            await db.InventoryBalances
                .Where(item => item.ProductId == source.ProductId && item.WarehouseId == source.WarehouseId)
                .Select(item => item.Quantity)
                .SingleAsync());
        Assert.False(await db.InventoryMovements.AnyAsync(item => item.ProductId == source.ProductId));
    }

    [Fact]
    public async Task Allocation_consultation_lists_active_reservations_and_deallocation_releases_them()
    {
        var source = await SeedAsync(5m);
        var created = await CreateOrderAsync(source, 5m);
        var submitted = await PatchVersionAsync(created.Id, "submit", created.Version);
        var allocated = await PatchVersionAsync(submitted.Id, "allocate", submitted.Version);

        var allocations = await fixture.Client.GetFromJsonAsync<PagedResult<InventoryAllocationListItemResponse>>(
            $"/api/inventory/allocations?page=1&pageSize=20&warehouseId={source.WarehouseId}");
        var allocation = Assert.Single(allocations!.Items);
        Assert.Equal(source.ProductId, allocation.ProductId);
        Assert.Equal(source.WarehouseId, allocation.WarehouseId);
        Assert.Equal(5m, allocation.AllocatedQuantityInBase);
        Assert.Equal("EA", allocation.BaseUnitOfMeasure);
        Assert.Equal(created.CustomerId, allocation.CustomerId);
        Assert.Equal("SalesOrder", allocation.BusinessObjectType);
        Assert.Equal(allocated.Id, allocation.BusinessObjectId);
        Assert.Equal(allocated.Number, allocation.BusinessObjectCode);

        var deallocationResponse = await fixture.Client.PatchAsJsonAsync(
            $"/api/sales-orders/{allocated.Id}/deallocate",
            new { version = allocated.Version });
        deallocationResponse.EnsureSuccessStatusCode();
        var deallocated = await deallocationResponse.Content.ReadFromJsonAsync<SalesOrderResponse>();
        Assert.NotNull(deallocated);
        Assert.Equal(Warehouse.Domain.Sales.SalesOrderStatus.Submitted, deallocated.Status);
        Assert.Equal(0m, Assert.Single(deallocated.Lines).ReservedQuantityInBase);

        var allocationsAfterRelease = await fixture.Client.GetFromJsonAsync<PagedResult<InventoryAllocationListItemResponse>>(
            $"/api/inventory/allocations?page=1&pageSize=20&warehouseId={source.WarehouseId}");
        Assert.Empty(allocationsAfterRelease!.Items);

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
        Assert.Equal(
            InventoryReservationStatus.Released,
            await db.InventoryReservations
                .Where(item => item.SalesOrderId == allocated.Id)
                .Select(item => item.Status)
                .SingleAsync());
        Assert.False(await db.InventoryMovements.AnyAsync(item => item.ProductId == source.ProductId));
    }

    [Fact]
    public async Task Released_allocation_can_be_allocated_again()
    {
        var source = await SeedAsync(5m);
        var created = await CreateOrderAsync(source, 7m);
        var submitted = await PatchVersionAsync(created.Id, "submit", created.Version);
        var allocated = await PatchVersionAsync(submitted.Id, "allocate", submitted.Version);
        var deallocated = await PatchVersionAsync(allocated.Id, "deallocate", allocated.Version);

        var reallocated = await PatchVersionAsync(deallocated.Id, "allocate", deallocated.Version);

        Assert.Equal(Warehouse.Domain.Sales.SalesOrderStatus.PartiallyAllocated, reallocated.Status);
        var line = Assert.Single(reallocated.Lines);
        Assert.Equal(5m, line.ReservedQuantityInBase);
        Assert.Equal(2m, line.RemainingQuantityInBase);

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
        var reservation = await db.InventoryReservations.SingleAsync(item => item.SalesOrderId == reallocated.Id);
        Assert.Equal(InventoryReservationStatus.Active, reservation.Status);
        Assert.Equal(5m, reservation.QuantityInBaseUnit);
        Assert.Null(reservation.ReleasedAtUtc);
        Assert.Null(reservation.ReleaseReason);
    }

    [Fact]
    public async Task Allocation_cannot_reserve_stock_already_reserved_by_another_order()
    {
        var source = await SeedAsync(5m);
        var first = await CreateOrderAsync(source, 5m);
        var firstSubmitted = await PatchVersionAsync(first.Id, "submit", first.Version);
        await PatchVersionAsync(firstSubmitted.Id, "allocate", firstSubmitted.Version);
        var second = await CreateOrderAsync(source, 5m);
        var secondSubmitted = await PatchVersionAsync(second.Id, "submit", second.Version);

        var response = await fixture.Client.PatchAsJsonAsync(
            $"/api/sales-orders/{secondSubmitted.Id}/allocate",
            new { version = secondSubmitted.Version });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<InventoryValidationProblem>();
        Assert.Equal(ApiErrorCodes.SalesOrderAllocationUnavailable, problem!.Code);

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
        Assert.Equal(
            5m,
            await db.InventoryReservations
                .Where(item => item.ProductId == source.ProductId && item.Status == InventoryReservationStatus.Active)
                .SumAsync(item => item.QuantityInBaseUnit));
        Assert.False(await db.InventoryReservations.AnyAsync(item => item.SalesOrderId == secondSubmitted.Id));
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

    private sealed record InventoryValidationProblem(
        string? Code,
        Dictionary<string, string[]>? ErrorCodes);
}
