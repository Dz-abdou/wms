using Microsoft.EntityFrameworkCore;
using Warehouse.Application.Common.Persistence;
using Warehouse.Domain.Inventory;

namespace Warehouse.Application.Inventory;

public sealed record InventoryStockPosition(
    decimal OnHandQuantity,
    decimal ReservedQuantity,
    decimal AvailableQuantity,
    int BalanceVersion);

public sealed record InventoryLotStockPosition(
    Guid LotId,
    string LotNumber,
    DateOnly? ExpiresOn,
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
    Guid? ActorUserId,
    Guid? LotId = null);

public sealed class InventoryStockService(IWarehouseDbContext dbContext, TimeProvider timeProvider)
{
    public async Task<InventoryStockPosition> GetPositionAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken)
    {
        var balances = await dbContext.InventoryBalances.AsNoTracking()
            .Where(candidate => candidate.ProductId == productId && candidate.WarehouseId == warehouseId)
            .ToListAsync(cancellationToken);
        var reservedQuantity = await GetReservedQuantityAsync(productId, warehouseId, null, cancellationToken);
        var onHandQuantity = balances.Sum(balance => balance.Quantity);

        return new InventoryStockPosition(
            onHandQuantity,
            reservedQuantity,
            Math.Max(0m, onHandQuantity - reservedQuantity),
            balances.Count == 1 ? balances[0].Version : 0);
    }

    public async Task<InventoryStockPosition> GetPositionAsync(
        Guid productId,
        Guid warehouseId,
        Guid? lotId,
        CancellationToken cancellationToken)
    {
        var balance = await FindBalanceAsync(productId, warehouseId, lotId, true, cancellationToken);
        var reservedQuantity = await GetReservedQuantityAsync(productId, warehouseId, lotId, cancellationToken);
        var onHandQuantity = balance?.Quantity ?? 0m;
        return new InventoryStockPosition(
            onHandQuantity,
            reservedQuantity,
            Math.Max(0m, onHandQuantity - reservedQuantity),
            balance?.Version ?? 0);
    }

    public async Task<IReadOnlyList<InventoryLotStockPosition>> GetLotPositionsAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken)
    {
        var balances = await (from balance in dbContext.InventoryBalances.AsNoTracking()
                              join lot in dbContext.InventoryLots.AsNoTracking() on balance.LotId equals lot.Id
                              where balance.ProductId == productId && balance.WarehouseId == warehouseId
                              select new { balance, lot })
            .ToListAsync(cancellationToken);
        var reservedByLot = await dbContext.InventoryReservations.AsNoTracking()
            .Where(reservation =>
                reservation.ProductId == productId &&
                reservation.WarehouseId == warehouseId &&
                reservation.LotId != null &&
                reservation.Status == InventoryReservationStatus.Active)
            .GroupBy(reservation => reservation.LotId)
            .Select(group => new { LotId = group.Key!.Value, Quantity = group.Sum(item => item.QuantityInBaseUnit) })
            .ToDictionaryAsync(item => item.LotId, item => item.Quantity, cancellationToken);

        return balances
            .Select(item =>
            {
                var reserved = reservedByLot.GetValueOrDefault(item.lot.Id);
                return new InventoryLotStockPosition(
                    item.lot.Id,
                    item.lot.Number,
                    item.lot.ExpiresOn,
                    item.balance.Quantity,
                    reserved,
                    Math.Max(0m, item.balance.Quantity - reserved),
                    item.balance.Version);
            })
            .OrderBy(item => item.ExpiresOn is null)
            .ThenBy(item => item.ExpiresOn)
            .ThenBy(item => item.LotNumber)
            .ToList();
    }

    /// <summary>
    /// Sellable positions per product: expired lots contribute no available quantity, matching allocation.
    /// Use <see cref="GetPositionAsync(Guid, Guid, CancellationToken)"/> for physical issue checks.
    /// </summary>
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
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var balances = await (from balance in dbContext.InventoryBalances.AsNoTracking()
                              join lot in dbContext.InventoryLots.AsNoTracking() on balance.LotId equals lot.Id into lots
                              from lot in lots.DefaultIfEmpty()
                              where balance.WarehouseId == warehouseId && distinctProductIds.Contains(balance.ProductId)
                              select new
                              {
                                  balance.ProductId,
                                  balance.LotId,
                                  balance.Quantity,
                                  balance.Version,
                                  ExpiresOn = lot == null ? null : lot.ExpiresOn
                              })
            .ToListAsync(cancellationToken);
        var reservedByBalance = await dbContext.InventoryReservations.AsNoTracking()
            .Where(reservation =>
                reservation.WarehouseId == warehouseId &&
                distinctProductIds.Contains(reservation.ProductId) &&
                reservation.Status == InventoryReservationStatus.Active)
            .GroupBy(reservation => new { reservation.ProductId, reservation.LotId })
            .Select(group => new { group.Key.ProductId, group.Key.LotId, Quantity = group.Sum(reservation => reservation.QuantityInBaseUnit) })
            .ToListAsync(cancellationToken);
        var reservedByKey = reservedByBalance.ToDictionary(item => (item.ProductId, item.LotId), item => item.Quantity);

        return distinctProductIds.ToDictionary(
            productId => productId,
            productId =>
            {
                var productBalances = balances.Where(balance => balance.ProductId == productId).ToList();
                var onHandQuantity = productBalances.Sum(balance => balance.Quantity);
                var reservedQuantity = reservedByBalance.Where(item => item.ProductId == productId).Sum(item => item.Quantity);
                var availableQuantity = productBalances
                    .Where(balance => !InventoryLotRules.IsExpired(balance.ExpiresOn, today))
                    .Sum(balance => Math.Max(0m, balance.Quantity - reservedByKey.GetValueOrDefault((productId, balance.LotId))));
                return new InventoryStockPosition(
                    onHandQuantity,
                    reservedQuantity,
                    availableQuantity,
                    productBalances.Count == 1 ? productBalances[0].Version : 0);
            });
    }

    public async Task<InventoryBalance> ReceiveAsync(
        Guid productId,
        Guid warehouseId,
        decimal quantityInBaseUnit,
        DateTime changedAtUtc,
        Guid? actorUserId,
        CancellationToken cancellationToken,
        Guid? lotId = null)
    {
        var balance = await FindBalanceAsync(productId, warehouseId, lotId, false, cancellationToken);
        if (balance is null)
        {
            balance = InventoryBalance.Create(productId, warehouseId, lotId, changedAtUtc, actorUserId);
            dbContext.InventoryBalances.Add(balance);
        }

        balance.ApplyAdjustment(quantityInBaseUnit, changedAtUtc, actorUserId);
        return balance;
    }

    public async Task<InventoryBalance> IssueAsync(
        InventoryStockIssueRequest request,
        CancellationToken cancellationToken)
    {
        var balance = await FindBalanceAsync(request.ProductId, request.WarehouseId, request.LotId, false, cancellationToken);
        var onHandQuantity = balance?.Quantity ?? 0m;
        var reservedQuantity = await GetReservedQuantityAsync(
            request.ProductId,
            request.WarehouseId,
            request.LotId,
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

    private Task<InventoryBalance?> FindBalanceAsync(
        Guid productId,
        Guid warehouseId,
        Guid? lotId,
        bool noTracking,
        CancellationToken cancellationToken)
    {
        var balances = noTracking ? dbContext.InventoryBalances.AsNoTracking() : dbContext.InventoryBalances.AsQueryable();
        return balances.SingleOrDefaultAsync(candidate =>
            candidate.ProductId == productId &&
            candidate.WarehouseId == warehouseId &&
            candidate.LotId == lotId,
            cancellationToken);
    }

    private Task<decimal> GetReservedQuantityAsync(
        Guid productId,
        Guid warehouseId,
        Guid? lotId,
        CancellationToken cancellationToken) =>
        dbContext.InventoryReservations.AsNoTracking()
            .Where(reservation =>
                reservation.ProductId == productId &&
                reservation.WarehouseId == warehouseId &&
                (lotId == null || reservation.LotId == lotId) &&
                reservation.Status == InventoryReservationStatus.Active)
            .GroupBy(_ => 1)
            .Select(group => group.Sum(reservation => reservation.QuantityInBaseUnit))
            .SingleOrDefaultAsync(cancellationToken);
}
