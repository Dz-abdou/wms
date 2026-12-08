using Warehouse.Domain.Inventory;

namespace Warehouse.UnitTests.Inventory;

public sealed class InventoryLotTests
{
    private static readonly DateTime CreatedAtUtc = new(2026, 8, 2, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Lot_number_is_normalized_and_expiry_cannot_change()
    {
        var lot = InventoryLot.Create(Guid.NewGuid(), " lot-001 ", new DateOnly(2026, 12, 31), CreatedAtUtc);

        Assert.Equal("LOT-001", lot.Number);
        Assert.Throws<InvalidOperationException>(() =>
            lot.EnsureExpiry(new DateOnly(2027, 1, 1), CreatedAtUtc.AddMinutes(1)));
    }

    [Fact]
    public void Missing_expiry_can_be_recorded_once()
    {
        var lot = InventoryLot.Create(Guid.NewGuid(), "LOT-002", null, CreatedAtUtc);
        var expiry = new DateOnly(2026, 12, 31);

        lot.EnsureExpiry(expiry, CreatedAtUtc.AddMinutes(1));

        Assert.Equal(expiry, lot.ExpiresOn);
    }

    [Theory]
    [InlineData(null, InventoryExpiryStatus.NoExpiry)]
    [InlineData(-1, InventoryExpiryStatus.Expired)]
    [InlineData(0, InventoryExpiryStatus.ExpiringSoon)]
    [InlineData(InventoryLotRules.ExpiringSoonDays, InventoryExpiryStatus.ExpiringSoon)]
    [InlineData(InventoryLotRules.ExpiringSoonDays + 1, InventoryExpiryStatus.Valid)]
    public void Expiry_status_follows_the_expiry_boundaries(int? daysFromToday, InventoryExpiryStatus expected)
    {
        var today = new DateOnly(2026, 8, 2);
        DateOnly? expiresOn = daysFromToday is { } days ? today.AddDays(days) : null;

        Assert.Equal(expected, InventoryLotRules.GetExpiryStatus(expiresOn, today));
        Assert.Equal(expected == InventoryExpiryStatus.Expired, InventoryLotRules.IsExpired(expiresOn, today));
    }
}
