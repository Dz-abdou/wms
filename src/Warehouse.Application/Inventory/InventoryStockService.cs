using Microsoft.EntityFrameworkCore;
using Warehouse.Application.Common.Persistence;
using Warehouse.Domain.Inventory;

namespace Warehouse.Application.Inventory;

public sealed record InventoryStockPosition(
    decimal OnHandQuantity,
    decimal ReservedQuantity,
    decimal AvailableQuantity,
    int BalanceVersion);

public sealed record InventoryStockIssueRequest(
    int LineIndex,
    Guid ProductId,
    Guid WarehouseId,
    decimal QuantityInBaseUnit,
    string BaseUnitOfMeasure,
    string WarehouseCode,
    string WarehouseName,
    DateTime ChangedAtUtc,
    Guid? ActorUserId);

public sealed class InventoryStockService(IWarehouseDbContext dbContext)
{
    public async Task<InventoryStockPosition> GetPositionAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken)
    {
        var balance = await dbContext.InventoryBalances.AsNoTracking()
            .SingleOrDefaultAsync(
                candidate => candidate.ProductId == productId && candidate.WarehouseId == warehouseId,
                cancellationToken);
        var reservedQuantity = await GetReservedQuantityAsync(productId, warehouseId, cancellationToken);
        var onHandQuantity = balance?.Quantity ?? 0m;

        return new InventoryStockPosition(
            onHandQuantity,
            reservedQuantity,
            Math.Max(0m, onHandQuantity - reservedQuantity),
            balance?.Version ?? 0);
    }

    public async Task<IReadOnlyDictionary<Guid, InventoryStockPosition>> GetPositionsAsync(
        Guid warehouseId,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
        {
            return new Dictionary<Guid, InventoryStockPosition>();
        }

        var distinctProductIds = productIds.Distinct().ToArray();
        var balances = await dbContext.InventoryBalances.AsNoTracking()
            .Where(balance =>
                balance.WarehouseId == warehouseId &&
                distinctProductIds.Contains(balance.ProductId))
            .ToDictionaryAsync(balance => balance.ProductId, cancellationToken);
        var reservedByProduct = await dbContext.InventoryReservations.AsNoTracking()
            .Where(reservation =>
                reservation.WarehouseId == warehouseId &&
                distinctProductIds.Contains(reservation.ProductId) &&
                reservation.Status == InventoryReservationStatus.Active)
            .GroupBy(reservation => reservation.ProductId)
            .Select(group => new
            {
                ProductId = group.Key,
                Quantity = group.Sum(reservation => reservation.QuantityInBaseUnit)
            })
            .ToDictionaryAsync(item => item.ProductId, item => item.Quantity, cancellationToken);

        return distinctProductIds.ToDictionary(
            productId => productId,
            productId =>
            {
                var balance = balances.GetValueOrDefault(productId);
                var onHandQuantity = balance?.Quantity ?? 0m;
                var reservedQuantity = reservedByProduct.GetValueOrDefault(productId);
                return new InventoryStockPosition(
                    onHandQuantity,
                    reservedQuantity,
                    Math.Max(0m, onHandQuantity - reservedQuantity),
                    balance?.Version ?? 0);
            });
    }

    public async Task<InventoryBalance> ReceiveAsync(
        Guid productId,
        Guid warehouseId,
        decimal quantityInBaseUnit,
        DateTime changedAtUtc,
        Guid? actorUserId,
        CancellationToken cancellationToken)
    {
        var balance = await dbContext.InventoryBalances.SingleOrDefaultAsync(
            candidate => candidate.ProductId == productId && candidate.WarehouseId == warehouseId,
            cancellationToken);
        if (balance is null)
        {
            balance = InventoryBalance.Create(productId, warehouseId, changedAtUtc, actorUserId);
            dbContext.InventoryBalances.Add(balance);
        }

        balance.ApplyAdjustment(quantityInBaseUnit, changedAtUtc, actorUserId);
        return balance;
    }

    public async Task<InventoryBalance> IssueAsync(
        InventoryStockIssueRequest request,
        CancellationToken cancellationToken)
    {
        var balance = await dbContext.InventoryBalances.SingleOrDefaultAsync(
            candidate => candidate.ProductId == request.ProductId && candidate.WarehouseId == request.WarehouseId,
            cancellationToken);
        var onHandQuantity = balance?.Quantity ?? 0m;
        var reservedQuantity = await GetReservedQuantityAsync(
            request.ProductId,
            request.WarehouseId,
            cancellationToken);
        var availableQuantity = Math.Max(0m, onHandQuantity - reservedQuantity);
        if (balance is null || request.QuantityInBaseUnit > availableQuantity)
        {
            throw new InsufficientInventoryException(
                request.LineIndex,
                request.ProductId,
                request.WarehouseId,
                onHandQuantity,
                reservedQuantity,
                availableQuantity,
                request.BaseUnitOfMeasure,
                request.WarehouseCode,
                request.WarehouseName);
        }

        balance.ApplyAdjustment(-request.QuantityInBaseUnit, request.ChangedAtUtc, request.ActorUserId);
        return balance;
    }

    private Task<decimal> GetReservedQuantityAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken) =>
        dbContext.InventoryReservations.AsNoTracking()
            .Where(reservation =>
                reservation.ProductId == productId &&
                reservation.WarehouseId == warehouseId &&
                reservation.Status == InventoryReservationStatus.Active)
            .GroupBy(_ => 1)
            .Select(group => group.Sum(reservation => reservation.QuantityInBaseUnit))
            .SingleOrDefaultAsync(cancellationToken);
}
