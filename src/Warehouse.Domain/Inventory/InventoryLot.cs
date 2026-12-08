using Warehouse.Domain.Common;

namespace Warehouse.Domain.Inventory;

public sealed class InventoryLot : PersistentEntity
{
    private InventoryLot(
        Guid id,
        Guid productId,
        string number,
        DateOnly? expiresOn,
        DateTime createdAtUtc,
        DateTime updatedAtUtc,
        Guid? createdByUserId,
        Guid? updatedByUserId)
        : base(id, createdAtUtc, updatedAtUtc, createdByUserId, updatedByUserId)
    {
        ProductId = RequireId(productId, nameof(productId));
        Number = NormalizeNumber(number);
        ExpiresOn = expiresOn;
    }

    public Guid ProductId { get; private set; }

    public string Number { get; private set; } = null!;

    public DateOnly? ExpiresOn { get; private set; }

    public static InventoryLot Create(
        Guid productId,
        string number,
        DateOnly? expiresOn,
        DateTime createdAtUtc,
        Guid? actorUserId = null) =>
        new(
            Guid.NewGuid(),
            productId,
            number,
            expiresOn,
            createdAtUtc,
            createdAtUtc,
            actorUserId,
            actorUserId);

    public void EnsureExpiry(DateOnly? expiresOn, DateTime updatedAtUtc, Guid? actorUserId = null)
    {
        if (ExpiresOn == expiresOn)
        {
            return;
        }

        if (ExpiresOn is not null && expiresOn is not null && ExpiresOn != expiresOn)
        {
            throw new InvalidOperationException("A lot expiry date cannot be changed.");
        }

        ExpiresOn = expiresOn;
        UpdatedAtUtc = EnsureUtc(updatedAtUtc);
        SetUpdatedByUser(actorUserId);
    }

    private static Guid RequireId(Guid value, string parameterName) =>
        value == Guid.Empty
            ? throw new ArgumentException("An identifier is required.", parameterName)
            : value;

    private static string NormalizeNumber(string? value)
    {
        var normalized = value?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > InventoryLotRules.MaxNumberLength)
        {
            throw new ArgumentException("A valid lot number is required.", nameof(value));
        }

        return normalized;
    }

    private static DateTime EnsureUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc
            ? value
            : throw new ArgumentException("Timestamp must be UTC.", nameof(value));
}

public enum InventoryExpiryStatus
{
    NoExpiry,
    Valid,
    ExpiringSoon,
    Expired
}

public static class InventoryLotRules
{
    public const int MaxNumberLength = 100;
    public const int ExpiringSoonDays = 30;

    /// <summary>A lot is expired from the day after its expiry date; it is still usable on that date.</summary>
    public static bool IsExpired(DateOnly? expiresOn, DateOnly today) => expiresOn < today;

    public static InventoryExpiryStatus GetExpiryStatus(DateOnly? expiresOn, DateOnly today) =>
        expiresOn switch
        {
            null => InventoryExpiryStatus.NoExpiry,
            { } date when date < today => InventoryExpiryStatus.Expired,
            { } date when date <= today.AddDays(ExpiringSoonDays) => InventoryExpiryStatus.ExpiringSoon,
            _ => InventoryExpiryStatus.Valid
        };
}
