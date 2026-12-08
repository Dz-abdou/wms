using Microsoft.EntityFrameworkCore;
using Warehouse.Application.Common.Errors;
using Warehouse.Application.Common.Persistence;
using Warehouse.Domain.Inventory;
using Warehouse.Domain.Products;

namespace Warehouse.Application.Inventory;

public sealed class InventoryLotService(IWarehouseDbContext dbContext)
{
    public async Task<Guid?> ResolveForReceiptAsync(Product product, InventoryLotInput? input, string propertyName, DateTime changedAtUtc, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (product.LotControlMode == LotControlMode.None)
        {
            EnsureNoLot(input, propertyName);
            return null;
        }

        if (input is null || (input.LotId is null && string.IsNullOrWhiteSpace(input.LotNumber))) throw RequiredLot(propertyName);
        var lot = await FindAsync(product.Id, input, propertyName, cancellationToken);
        if (lot is null)
        {
            EnsureExpiry(product, input.ExpiresOn, propertyName);
            lot = InventoryLot.Create(product.Id, input.LotNumber!, input.ExpiresOn, changedAtUtc, actorUserId);
            dbContext.InventoryLots.Add(lot);
        }
        else
        {
            EnsureExpiry(product, input.ExpiresOn ?? lot.ExpiresOn, propertyName);
            if (input.ExpiresOn is not null)
            {
                lot.EnsureExpiry(input.ExpiresOn, changedAtUtc, actorUserId);
            }
        }

        return lot.Id;
    }

    public async Task<Guid?> ResolveForIssueAsync(Product product, InventoryLotInput? input, string propertyName, CancellationToken cancellationToken)
    {
        if (product.LotControlMode == LotControlMode.None)
        {
            EnsureNoLot(input, propertyName);
            return null;
        }

        if (input is null || (input.LotId is null && string.IsNullOrWhiteSpace(input.LotNumber))) throw RequiredLot(propertyName);
        var lot = await FindAsync(product.Id, input, propertyName, cancellationToken);
        if (lot is null) throw new InventoryLotValidationException(propertyName, ApiErrorCodes.InventoryLotUnavailable, "The selected lot is unavailable for this product.");
        return lot.Id;
    }

    private async Task<InventoryLot?> FindAsync(Guid productId, InventoryLotInput input, string propertyName, CancellationToken cancellationToken)
    {
        if (input.LotId is { } lotId)
        {
            var lot = await dbContext.InventoryLots.SingleOrDefaultAsync(candidate => candidate.Id == lotId && candidate.ProductId == productId, cancellationToken);
            return lot ?? throw new InventoryLotValidationException(propertyName, ApiErrorCodes.InventoryLotUnavailable, "The selected lot is unavailable for this product.");
        }

        return await dbContext.InventoryLots.SingleOrDefaultAsync(candidate => candidate.ProductId == productId && candidate.Number == input.LotNumber!.Trim().ToUpperInvariant(), cancellationToken);
    }

    private static void EnsureNoLot(InventoryLotInput? input, string propertyName)
    {
        if (input is not null && (input.LotId is not null || !string.IsNullOrWhiteSpace(input.LotNumber) || input.ExpiresOn is not null))
            throw new InventoryLotValidationException(propertyName, ApiErrorCodes.InventoryLotNotAllowed, "This product is not lot controlled.");
    }

    private static void EnsureExpiry(Product product, DateOnly? expiresOn, string propertyName)
    {
        if (product.LotControlMode == LotControlMode.LotAndExpiry && expiresOn is null)
            throw new InventoryLotValidationException(propertyName, ApiErrorCodes.InventoryLotExpiryRequired, "An expiry date is required for this product's lots.");
    }

    private static InventoryLotValidationException RequiredLot(string propertyName) =>
        new(propertyName, ApiErrorCodes.InventoryLotRequired, "A lot is required for this product.");
}
