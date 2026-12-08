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
}
