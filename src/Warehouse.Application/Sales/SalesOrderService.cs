using Microsoft.EntityFrameworkCore;
using Warehouse.Application.Common.Errors;
using Warehouse.Application.Common.Identity;
using Warehouse.Application.Common.Models;
using Warehouse.Application.Common.Numbering;
using Warehouse.Application.Common.Pagination;
using Warehouse.Application.Common.Persistence;
using Warehouse.Application.Inventory;
using Warehouse.Domain.Customers;
using Warehouse.Domain.Inventory;
using Warehouse.Domain.Numbering;
using Warehouse.Domain.Products;
using Warehouse.Domain.Sales;
using WarehouseEntity = Warehouse.Domain.Warehouses.Warehouse;

namespace Warehouse.Application.Sales;

public sealed class SalesOrderService(
    IWarehouseDbContext dbContext,
    TimeProvider timeProvider,
    ICurrentUser currentUser,
    IDocumentNumberService documentNumbers,
    InventoryStockService inventoryStock)
{
    public async Task<PagedResult<SalesOrderResponse>> GetListAsync(SalesOrderListQuery query, CancellationToken cancellationToken)
    {
        var orders = dbContext.SalesOrders.AsNoTracking();
        if (query.Status is { } status) orders = orders.Where(order => order.Status == status);
        if (query.CustomerId is { } customerId) orders = orders.Where(order => order.CustomerId == customerId);
        if (query.FromOrderDate is { } fromDate) orders = orders.Where(order => order.OrderDate >= fromDate);
        if (query.ToOrderDate is { } toDate) orders = orders.Where(order => order.OrderDate <= toDate);
        var totalCount = await orders.CountAsync(cancellationToken);
        var items = await orders.OrderByDescending(order => order.CreatedAtUtc).Skip((query.Page - PaginationConstants.DefaultPage) * query.PageSize).Take(query.PageSize).Include(order => order.Lines).ToListAsync(cancellationToken);
        var allocationsByLine = await GetLineAllocationsAsync(items.Select(item => item.Id).ToArray(), cancellationToken);
        return new PagedResult<SalesOrderResponse>(items.Select(order => ToResponse(order, allocationsByLine)).ToList(), query.Page, query.PageSize, totalCount);
    }

    public async Task<SalesOrderResponse> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var order = await FindAsync(id, true, cancellationToken);
        return ToResponse(order, await GetLineAllocationsAsync([id], cancellationToken));
    }

    public async Task<IReadOnlyList<SalesOrderAvailabilityResponse>> GetAvailabilityAsync(
        SalesOrderAvailabilityQuery query,
        CancellationToken cancellationToken)
    {
        await EnsureFulfillmentWarehouseAsync(query.FulfillmentWarehouseId, cancellationToken);
        var productIds = query.ProductIds.Distinct().Where(id => id != Guid.Empty).ToArray();
        if (productIds.Length == 0) return [];

        var products = await dbContext.Products.AsNoTracking()
            .Where(product => productIds.Contains(product.Id) && product.IsActive)
            .Select(product => new { product.Id, product.BaseUnitOfMeasure })
            .ToListAsync(cancellationToken);
        var positions = await inventoryStock.GetPositionsAsync(
            query.FulfillmentWarehouseId,
            productIds,
            cancellationToken);

        return products.Select(product => new SalesOrderAvailabilityResponse(
            product.Id,
            product.BaseUnitOfMeasure,
            positions.GetValueOrDefault(product.Id)?.AvailableQuantity ?? 0m)).ToList();
    }

    public async Task<SalesOrderResponse> CreateAsync(SalesOrderInput input, CancellationToken cancellationToken)
    {
        SalesOrderResponse? response = null;
        await dbContext.ExecuteInTransactionAsync(async token =>
        {
            var customer = await EnsureCustomerAsync(input.CustomerId, token);
            var address = await EnsureShippingAddressAsync(input.CustomerId, input.ShippingAddressId, token);
            var warehouse = await EnsureFulfillmentWarehouseAsync(input.FulfillmentWarehouseId, token);
            var currencyCode = await EnsureCurrencyAsync(input.CurrencyCode, token);
            var lines = await ResolveLinesAsync(input.Lines ?? [], token);
            var now = UtcNow();
            var actor = currentUser.UserId ?? throw new SalesOrderFieldValidationException("OwnerUserId", ApiErrorCodes.ValidationRequired, "An authenticated sales owner is required.");
            var order = SalesOrder.Create(await documentNumbers.AllocateAsync(DocumentNumberCodes.SalesOrder, now, token), customer.Id, customer.Code, customer.TradingName ?? customer.LegalName, address.Id, warehouse.Id, warehouse.Code, warehouse.Name, ToSnapshot(address), currencyCode, input.OrderDate, input.RequestedShipDate, input.CustomerReference, input.DeliveryInstructions ?? address.DeliveryInstructions ?? customer.DeliveryInstructions, actor, now);
            order.ReplaceLines(lines, now, actor);
            dbContext.SalesOrders.Add(order);
            await SaveAsync(order.Id, token);
            response = ToResponse(order, EmptyAllocations);
        }, cancellationToken);
        return response ?? throw new InvalidOperationException("Sales order did not produce a result.");
    }

    public async Task<SalesOrderResponse> UpdateAsync(Guid id, SalesOrderInput input, CancellationToken cancellationToken)
    {
        var order = await FindAsync(id, false, cancellationToken);
        if (order.Status != SalesOrderStatus.Draft) throw new SalesOrderImmutableException(id);
        var version = input.Version ?? throw new SalesOrderFieldValidationException("Version", ApiErrorCodes.ValidationRequired, "A sales-order version is required when updating a draft.");
        if (version != order.Version) throw new SalesOrderConcurrencyException(id);
        var customer = await EnsureCustomerAsync(input.CustomerId, cancellationToken);
        var address = await EnsureShippingAddressAsync(input.CustomerId, input.ShippingAddressId, cancellationToken);
        var warehouse = await EnsureFulfillmentWarehouseAsync(input.FulfillmentWarehouseId, cancellationToken);
        var lines = await ResolveLinesAsync(input.Lines ?? [], cancellationToken);
        var now = UtcNow();
        var actor = currentUser.UserId ?? throw new SalesOrderFieldValidationException("OwnerUserId", ApiErrorCodes.ValidationRequired, "An authenticated sales owner is required.");
        order.UpdateDraft(customer.Id, customer.Code, customer.TradingName ?? customer.LegalName, address.Id, warehouse.Id, warehouse.Code, warehouse.Name, ToSnapshot(address), await EnsureCurrencyAsync(input.CurrencyCode, cancellationToken), input.OrderDate, input.RequestedShipDate, input.CustomerReference, input.DeliveryInstructions ?? address.DeliveryInstructions ?? customer.DeliveryInstructions, version, now, actor);
        order.ReplaceLines(lines, now, actor);
        await SaveAsync(id, cancellationToken);
        return ToResponse(order, EmptyAllocations);
    }

    public async Task<SalesOrderResponse> SubmitAsync(Guid id, SalesOrderVersionInput input, CancellationToken cancellationToken)
    {
        var order = await FindAsync(id, false, cancellationToken);
        if (order.Status != SalesOrderStatus.Draft) throw new SalesOrderImmutableException(id);
        if (order.Version != input.Version) throw new SalesOrderConcurrencyException(id);
        await EnsureCustomerAsync(order.CustomerId, cancellationToken);
        order.Submit(UtcNow(), currentUser.UserId ?? throw new SalesOrderFieldValidationException("OwnerUserId", ApiErrorCodes.ValidationRequired, "An authenticated sales owner is required."));
        await SaveAsync(id, cancellationToken);
        return ToResponse(order, EmptyAllocations);
    }

    public async Task<SalesOrderResponse> AllocateAsync(Guid id, SalesOrderVersionInput input, CancellationToken cancellationToken)
    {
        SalesOrderResponse? response = null;
        await dbContext.ExecuteInTransactionAsync(async token =>
        {
            var order = await FindAsync(id, false, token);
            if (order.Status is not (SalesOrderStatus.Submitted or SalesOrderStatus.PartiallyAllocated))
                throw new SalesOrderInvalidTransitionException(id);
            if (order.Version != input.Version) throw new SalesOrderConcurrencyException(id);

            var actor = currentUser.UserId ?? throw new SalesOrderFieldValidationException("OwnerUserId", ApiErrorCodes.ValidationRequired, "An authenticated sales owner is required.");
            var now = UtcNow();
            var productIds = order.Lines.Select(line => line.ProductId).Distinct().ToArray();
            var orderReservations = await dbContext.InventoryReservations
                .Where(reservation => reservation.SalesOrderId == order.Id)
                .ToListAsync(token);
            var activeReservations = orderReservations
                .Where(reservation => reservation.Status == InventoryReservationStatus.Active)
                .ToList();
            var reservedByBalance = await dbContext.InventoryReservations.AsNoTracking()
                .Where(reservation => reservation.WarehouseId == order.FulfillmentWarehouseId && productIds.Contains(reservation.ProductId) && reservation.Status == InventoryReservationStatus.Active)
                .GroupBy(reservation => new { reservation.ProductId, reservation.LotId })
                .Select(group => new { group.Key.ProductId, group.Key.LotId, Quantity = group.Sum(item => item.QuantityInBaseUnit) })
                .ToListAsync(token);
            var reservedByKey = reservedByBalance.ToDictionary(item => (item.ProductId, item.LotId), item => item.Quantity);
            var products = await dbContext.Products.AsNoTracking()
                .Where(product => productIds.Contains(product.Id))
                .ToDictionaryAsync(product => product.Id, token);
            var balances = await dbContext.InventoryBalances
                .Where(balance => balance.WarehouseId == order.FulfillmentWarehouseId && productIds.Contains(balance.ProductId))
                .ToListAsync(token);
            var lots = await dbContext.InventoryLots.AsNoTracking()
                .Where(lot => productIds.Contains(lot.ProductId))
                .ToDictionaryAsync(lot => lot.Id, token);

            var allocatedAny = false;
            foreach (var line in order.Lines)
            {
                var alreadyReserved = activeReservations
                    .Where(reservation => reservation.SalesOrderLineId == line.Id)
                    .Sum(reservation => reservation.QuantityInBaseUnit);
                var remaining = line.QuantityInBaseUnit - alreadyReserved;
                if (remaining <= 0m) continue;
                var product = products[line.ProductId];
                var candidates = balances
                    .Where(balance => balance.ProductId == line.ProductId &&
                        (product.LotControlMode == LotControlMode.None ? balance.LotId is null : balance.LotId is not null))
                    .Select(balance => new
                    {
                        Balance = balance,
                        Lot = balance.LotId is { } lotId ? lots.GetValueOrDefault(lotId) : null,
                        Available = Math.Max(0m, balance.Quantity - reservedByKey.GetValueOrDefault((balance.ProductId, balance.LotId)))
                    })
                    .Where(candidate => candidate.Available > 0m &&
                        (candidate.Lot is null || candidate.Lot.ExpiresOn is null || candidate.Lot.ExpiresOn >= DateOnly.FromDateTime(now)))
                    .OrderBy(candidate => candidate.Lot is null || candidate.Lot.ExpiresOn is null)
                    .ThenBy(candidate => candidate.Lot!.ExpiresOn)
                    .ThenBy(candidate => candidate.Lot!.CreatedAtUtc)
                    .ThenBy(candidate => candidate.Lot!.Number)
                    .ToList();

                foreach (var candidate in candidates)
                {
                    var quantityToReserve = Math.Min(remaining, candidate.Available);
                    if (quantityToReserve <= 0m) continue;
                    var reservation = orderReservations.SingleOrDefault(item =>
                        item.SalesOrderLineId == line.Id && item.LotId == candidate.Balance.LotId);
                    if (reservation is null)
                    {
                        reservation = InventoryReservation.Create(
                            order.Id,
                            line.Id,
                            line.ProductId,
                            order.FulfillmentWarehouseId,
                            candidate.Balance.LotId,
                            quantityToReserve,
                            now,
                            actor);
                        dbContext.InventoryReservations.Add(reservation);
                        orderReservations.Add(reservation);
                        activeReservations.Add(reservation);
                    }
                    else if (reservation.Status == InventoryReservationStatus.Released)
                    {
                        reservation.Reactivate(quantityToReserve, now, actor);
                        activeReservations.Add(reservation);
                    }
                    else
                    {
                        reservation.Increase(quantityToReserve, now, actor);
                    }

                    candidate.Balance.RecordReservationChange(now, actor);
                    reservedByKey[(candidate.Balance.ProductId, candidate.Balance.LotId)] =
                        reservedByKey.GetValueOrDefault((candidate.Balance.ProductId, candidate.Balance.LotId)) + quantityToReserve;
                    remaining -= quantityToReserve;
                    allocatedAny = true;
                    if (remaining <= 0m) break;
                }
            }

            if (!allocatedAny)
                throw new SalesOrderFieldValidationException("Lines", ApiErrorCodes.SalesOrderAllocationUnavailable, "No additional stock is available to allocate.");

            var isFullyAllocated = order.Lines.All(line =>
                activeReservations.Where(reservation => reservation.SalesOrderLineId == line.Id)
                    .Sum(reservation => reservation.QuantityInBaseUnit) >= line.QuantityInBaseUnit);
            order.RecordAllocation(isFullyAllocated, now, actor);
            await SaveAsync(order.Id, token);
            response = ToResponse(order, ToLineAllocations(activeReservations
                .Select(reservation =>
                {
                    var lot = reservation.LotId is { } lotId ? lots.GetValueOrDefault(lotId) : null;
                    return (reservation.SalesOrderLineId, new SalesOrderLineAllocationResponse(reservation.LotId, lot?.Number, lot?.ExpiresOn, reservation.QuantityInBaseUnit));
                })));
        }, cancellationToken);
        return response ?? throw new InvalidOperationException("Sales-order allocation did not produce a result.");
    }

    public async Task<SalesOrderResponse> CancelAsync(Guid id, SalesOrderCancelInput input, CancellationToken cancellationToken)
    {
        var order = await FindAsync(id, false, cancellationToken);
        if (order.Version != input.Version) throw new SalesOrderConcurrencyException(id);
        if (order.Status is not (SalesOrderStatus.Draft or SalesOrderStatus.Submitted or SalesOrderStatus.PartiallyAllocated or SalesOrderStatus.Allocated)) throw new SalesOrderInvalidTransitionException(id);
        var now = UtcNow();
        var actor = currentUser.UserId ?? throw new SalesOrderFieldValidationException("OwnerUserId", ApiErrorCodes.ValidationRequired, "An authenticated sales owner is required.");
        await ReleaseReservationsAsync(order, input.Reason, now, actor, cancellationToken);
        order.Cancel(input.Reason, now, actor);
        await SaveAsync(id, cancellationToken);
        return ToResponse(order, EmptyAllocations);
    }

    public async Task<SalesOrderResponse> DeallocateAsync(
        Guid id,
        SalesOrderDeallocateInput input,
        CancellationToken cancellationToken)
    {
        var order = await FindAsync(id, false, cancellationToken);
        if (order.Version != input.Version) throw new SalesOrderConcurrencyException(id);
        if (order.Status is not (SalesOrderStatus.PartiallyAllocated or SalesOrderStatus.Allocated))
            throw new SalesOrderInvalidTransitionException(id);

        var now = UtcNow();
        var actor = currentUser.UserId ?? throw new SalesOrderFieldValidationException(
            "OwnerUserId",
            ApiErrorCodes.ValidationRequired,
            "An authenticated sales owner is required.");
        const string releaseReason = "Allocation released manually.";
        await ReleaseReservationsAsync(order, releaseReason, now, actor, cancellationToken);
        order.ReleaseAllocation(releaseReason, now, actor);
        await SaveAsync(id, cancellationToken);
        return ToResponse(order, EmptyAllocations);
    }

    private async Task<SalesOrder> FindAsync(Guid id, bool noTracking, CancellationToken token) => await (noTracking ? dbContext.SalesOrders.AsNoTracking() : dbContext.SalesOrders).Include(order => order.Lines).Include(order => order.StatusHistory).SingleOrDefaultAsync(order => order.Id == id, token) ?? throw new SalesOrderNotFoundException(id);
    private async Task<Customer> EnsureCustomerAsync(Guid id, CancellationToken token)
    {
        var customer = await dbContext.Customers.SingleOrDefaultAsync(item => item.Id == id, token);
        if (customer is null || !customer.IsActive) throw new SalesOrderFieldValidationException("CustomerId", ApiErrorCodes.SalesOrderCustomerUnavailable, "The selected customer is unavailable.");
        return customer;
    }
    private async Task<CustomerAddress> EnsureShippingAddressAsync(Guid customerId, Guid addressId, CancellationToken token) => await dbContext.CustomerAddresses.SingleOrDefaultAsync(item => item.CustomerId == customerId && item.Id == addressId && item.IsShippingAddress, token) ?? throw new SalesOrderFieldValidationException("ShippingAddressId", ApiErrorCodes.SalesOrderShippingAddressUnavailable, "Select a shipping address for the selected customer.");
    private async Task<WarehouseEntity> EnsureFulfillmentWarehouseAsync(Guid id, CancellationToken token)
    {
        var warehouse = await dbContext.Warehouses.SingleOrDefaultAsync(item => item.Id == id && item.IsActive, token);
        return warehouse ?? throw new SalesOrderFieldValidationException("FulfillmentWarehouseId", ApiErrorCodes.SalesOrderFulfillmentWarehouseUnavailable, "Select an active fulfilment warehouse.");
    }
    private async Task<string> EnsureCurrencyAsync(string? currencyCode, CancellationToken token)
    {
        var normalized = currencyCode?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalized) || !await dbContext.Currencies.AnyAsync(item => item.Code == normalized && item.IsActive, token)) throw new SalesOrderFieldValidationException("CurrencyCode", ApiErrorCodes.SalesOrderCurrencyUnavailable, "The selected currency is unavailable.");
        return normalized;
    }
    private async Task<IReadOnlyList<SalesOrderLine>> ResolveLinesAsync(IReadOnlyList<SalesOrderLineInput> inputs, CancellationToken token)
    {
        var duplicate = inputs.Select((input, index) => (input, index)).GroupBy(item => item.input.ProductId).SelectMany(group => group.Skip(1)).FirstOrDefault();
        if (duplicate.input is not null) throw new SalesOrderFieldValidationException($"Lines[{duplicate.index}].ProductId", ApiErrorCodes.SalesOrderDuplicateProduct, "Each product can be selected only once.");
        var products = await dbContext.Products.Where(product => inputs.Select(input => input.ProductId).Contains(product.Id)).ToDictionaryAsync(product => product.Id, token);
        var lines = new List<SalesOrderLine>();
        foreach (var (input, index) in inputs.Select((input, index) => (input, index)))
        {
            if (!products.TryGetValue(input.ProductId, out var product) || !product.IsActive) throw new SalesOrderFieldValidationException($"Lines[{index}].ProductId", ApiErrorCodes.SalesOrderProductUnavailable, "The selected product is unavailable.");
            try { lines.Add(SalesOrderLine.Create(index + 1, product, input.UnitOfMeasure, input.Quantity)); }
            catch (ArgumentException) { throw new SalesOrderFieldValidationException($"Lines[{index}].Quantity", ApiErrorCodes.SalesOrderQuantityUnitInvalid, "The quantity is not valid for the selected unit."); }
        }
        return lines;
    }
    private async Task SaveAsync(Guid id, CancellationToken token) { try { await dbContext.SaveChangesAsync(token); } catch (DbUpdateConcurrencyException exception) { throw new SalesOrderConcurrencyException(id, exception); } }
    private static SalesOrderShippingAddress ToSnapshot(CustomerAddress address) => new(address.Label, address.AddressLine1, address.AddressLine2, address.City, address.PostalCode, address.CountryCode, address.DeliveryInstructions);
    private async Task<IReadOnlyDictionary<Guid, IReadOnlyList<SalesOrderLineAllocationResponse>>> GetLineAllocationsAsync(IEnumerable<Guid> salesOrderIds, CancellationToken token)
    {
        var allocations = await (
            from reservation in dbContext.InventoryReservations.AsNoTracking()
            where salesOrderIds.Contains(reservation.SalesOrderId) && reservation.Status == InventoryReservationStatus.Active
            join lot in dbContext.InventoryLots.AsNoTracking() on reservation.LotId equals lot.Id into lotJoin
            from lot in lotJoin.DefaultIfEmpty()
            select new
            {
                reservation.SalesOrderLineId,
                reservation.LotId,
                LotNumber = lot == null ? null : lot.Number,
                LotExpiresOn = lot == null ? null : lot.ExpiresOn,
                reservation.QuantityInBaseUnit
            })
            .ToListAsync(token);
        return ToLineAllocations(allocations.Select(item =>
            (item.SalesOrderLineId, new SalesOrderLineAllocationResponse(item.LotId, item.LotNumber, item.LotExpiresOn, item.QuantityInBaseUnit))));
    }
    private static IReadOnlyDictionary<Guid, IReadOnlyList<SalesOrderLineAllocationResponse>> ToLineAllocations(IEnumerable<(Guid LineId, SalesOrderLineAllocationResponse Allocation)> allocations) =>
        allocations
            .GroupBy(item => item.LineId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<SalesOrderLineAllocationResponse>)group
                    .Select(item => item.Allocation)
                    .OrderBy(allocation => allocation.LotExpiresOn is null)
                    .ThenBy(allocation => allocation.LotExpiresOn)
                    .ThenBy(allocation => allocation.LotNumber, StringComparer.Ordinal)
                    .ToList());
    private async Task ReleaseReservationsAsync(
        SalesOrder order,
        string? reason,
        DateTime releasedAtUtc,
        Guid actor,
        CancellationToken token)
    {
        var reservations = await dbContext.InventoryReservations
            .Where(reservation =>
                reservation.SalesOrderId == order.Id &&
                reservation.Status == InventoryReservationStatus.Active)
            .ToListAsync(token);
        var balanceKeys = reservations
            .Select(reservation => (reservation.ProductId, reservation.LotId))
            .Distinct()
            .ToArray();
        var balances = await dbContext.InventoryBalances
            .Where(balance => balance.WarehouseId == order.FulfillmentWarehouseId)
            .ToListAsync(token);
        var balancesByKey = balances
            .Where(balance => balanceKeys.Contains((balance.ProductId, balance.LotId)))
            .ToDictionary(balance => (balance.ProductId, balance.LotId));

        foreach (var reservation in reservations)
        {
            reservation.Release(reason, releasedAtUtc, actor);
            balancesByKey[(reservation.ProductId, reservation.LotId)].RecordReservationChange(releasedAtUtc, actor);
        }
    }
    private static readonly IReadOnlyDictionary<Guid, IReadOnlyList<SalesOrderLineAllocationResponse>> EmptyAllocations = new Dictionary<Guid, IReadOnlyList<SalesOrderLineAllocationResponse>>();
    private static SalesOrderResponse ToResponse(SalesOrder order, IReadOnlyDictionary<Guid, IReadOnlyList<SalesOrderLineAllocationResponse>> allocationsByLine) => new(order.Id, order.Number, order.CustomerId, order.CustomerCode, order.CustomerName, order.ShippingAddressId, new SalesOrderAddressResponse(order.ShippingAddress.Label, order.ShippingAddress.AddressLine1, order.ShippingAddress.AddressLine2, order.ShippingAddress.City, order.ShippingAddress.PostalCode, order.ShippingAddress.CountryCode, order.ShippingAddress.DeliveryInstructions), order.FulfillmentWarehouseId, order.FulfillmentWarehouseCode, order.FulfillmentWarehouseName, order.CurrencyCode, order.OrderDate, order.RequestedShipDate, order.CustomerReference, order.DeliveryInstructions, order.OwnerUserId, order.Status, order.Lines.Select(line => { var allocations = allocationsByLine.GetValueOrDefault(line.Id) ?? []; var reserved = allocations.Sum(allocation => allocation.QuantityInBase); return new SalesOrderLineResponse(line.Id, line.LineNumber, line.ProductId, line.ProductSku, line.ProductName, line.UnitOfMeasure, line.Quantity, line.QuantityInBaseUnit, line.ConversionFactorToBaseUnit, reserved, Math.Max(0m, line.QuantityInBaseUnit - reserved), allocations); }).ToList(), order.Version, order.SubmittedAtUtc, order.StatusHistory.Select(item => new SalesOrderStatusHistoryResponse(item.Id, item.PreviousStatus, item.Status, item.ChangedAtUtc, item.ActorUserId, item.Reason)).ToList(), order.CreatedAtUtc, order.UpdatedAtUtc);
    private DateTime UtcNow() => timeProvider.GetUtcNow().UtcDateTime;
}
