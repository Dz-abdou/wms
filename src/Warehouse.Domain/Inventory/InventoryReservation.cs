using Warehouse.Domain.Common;

namespace Warehouse.Domain.Inventory;

public enum InventoryReservationStatus
{
    Active,
    Released
}

public sealed class InventoryReservation : PersistentEntity
{
    private InventoryReservation(
        Guid id,
        Guid salesOrderId,
        Guid salesOrderLineId,
        Guid productId,
        Guid warehouseId,
        Guid? lotId,
        decimal quantityInBaseUnit,
        InventoryReservationStatus status,
        DateTime allocatedAtUtc,
        DateTime? releasedAtUtc,
        string? releaseReason,
        DateTime createdAtUtc,
        DateTime updatedAtUtc,
        Guid? createdByUserId,
        Guid? updatedByUserId)
        : base(id, createdAtUtc, updatedAtUtc, createdByUserId, updatedByUserId)
    {
        SalesOrderId = RequireId(salesOrderId, nameof(salesOrderId));
        SalesOrderLineId = RequireId(salesOrderLineId, nameof(salesOrderLineId));
        ProductId = RequireId(productId, nameof(productId));
        WarehouseId = RequireId(warehouseId, nameof(warehouseId));
        LotId = lotId;
        QuantityInBaseUnit = RequirePositive(quantityInBaseUnit, nameof(quantityInBaseUnit));
        Status = status;
        AllocatedAtUtc = allocatedAtUtc;
        ReleasedAtUtc = releasedAtUtc;
        ReleaseReason = releaseReason;
    }

    public Guid SalesOrderId { get; private set; }
    public Guid SalesOrderLineId { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid? LotId { get; private set; }
    public decimal QuantityInBaseUnit { get; private set; }
    public InventoryReservationStatus Status { get; private set; }
    public DateTime AllocatedAtUtc { get; private set; }
    public DateTime? ReleasedAtUtc { get; private set; }
    public string? ReleaseReason { get; private set; }

    public static InventoryReservation Create(Guid salesOrderId, Guid salesOrderLineId, Guid productId, Guid warehouseId, Guid? lotId, decimal quantityInBaseUnit, DateTime allocatedAtUtc, Guid actorUserId) =>
        new(Guid.NewGuid(), salesOrderId, salesOrderLineId, productId, warehouseId, lotId, quantityInBaseUnit, InventoryReservationStatus.Active, allocatedAtUtc, null, null, allocatedAtUtc, allocatedAtUtc, RequireId(actorUserId, nameof(actorUserId)), actorUserId);

    public static InventoryReservation Create(Guid salesOrderId, Guid salesOrderLineId, Guid productId, Guid warehouseId, decimal quantityInBaseUnit, DateTime allocatedAtUtc, Guid actorUserId) =>
        Create(salesOrderId, salesOrderLineId, productId, warehouseId, null, quantityInBaseUnit, allocatedAtUtc, actorUserId);

    public void Increase(decimal quantityInBaseUnit, DateTime changedAtUtc, Guid actorUserId)
    {
        EnsureActive();
        QuantityInBaseUnit += RequirePositive(quantityInBaseUnit, nameof(quantityInBaseUnit));
        EnsureUtc(changedAtUtc, nameof(changedAtUtc));
        UpdatedAtUtc = changedAtUtc;
        SetUpdatedByUser(RequireId(actorUserId, nameof(actorUserId)));
    }

    public void Reactivate(decimal quantityInBaseUnit, DateTime allocatedAtUtc, Guid actorUserId)
    {
        if (Status != InventoryReservationStatus.Released)
            throw new InvalidOperationException("Only released reservations can be reactivated.");
        QuantityInBaseUnit = RequirePositive(quantityInBaseUnit, nameof(quantityInBaseUnit));
        EnsureUtc(allocatedAtUtc, nameof(allocatedAtUtc));
        Status = InventoryReservationStatus.Active;
        AllocatedAtUtc = allocatedAtUtc;
        ReleasedAtUtc = null;
        ReleaseReason = null;
        UpdatedAtUtc = allocatedAtUtc;
        SetUpdatedByUser(RequireId(actorUserId, nameof(actorUserId)));
    }

    public void Release(string? reason, DateTime releasedAtUtc, Guid actorUserId)
    {
        EnsureActive();
        EnsureUtc(releasedAtUtc, nameof(releasedAtUtc));
        Status = InventoryReservationStatus.Released;
        ReleasedAtUtc = releasedAtUtc;
        ReleaseReason = NormalizeOptional(reason, InventoryReservationRules.MaxReleaseReasonLength, nameof(reason));
        UpdatedAtUtc = releasedAtUtc;
        SetUpdatedByUser(RequireId(actorUserId, nameof(actorUserId)));
    }

    private void EnsureActive()
    {
        if (Status != InventoryReservationStatus.Active)
            throw new InvalidOperationException("Only active reservations can be changed.");
    }

    private static Guid RequireId(Guid value, string name) => value == Guid.Empty ? throw new ArgumentException("An identifier is required.", name) : value;
    private static decimal RequirePositive(decimal value, string name) => value <= 0m ? throw new ArgumentOutOfRangeException(name, "Quantity must be positive.") : value;
    private static void EnsureUtc(DateTime value, string name) { if (value.Kind != DateTimeKind.Utc) throw new ArgumentException("Timestamp must be UTC.", name); }
    private static string? NormalizeOptional(string? value, int maxLength, string name)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized)) return null;
        if (normalized.Length > maxLength) throw new ArgumentOutOfRangeException(name);
        return normalized;
    }
}

public static class InventoryReservationRules
{
    public const int MaxReleaseReasonLength = 500;
}
