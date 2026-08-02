using Warehouse.Domain.Inventory;

namespace Warehouse.UnitTests.Inventory;

public sealed class InventoryReservationTests
{
    private static readonly DateTime AllocatedAtUtc = new(2026, 8, 2, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Active_reservation_can_increase_then_release()
    {
        var actorId = Guid.NewGuid();
        var reservation = InventoryReservation.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 3m, AllocatedAtUtc, actorId);

        reservation.Increase(2m, AllocatedAtUtc.AddMinutes(1), actorId);
        reservation.Release("Order cancelled", AllocatedAtUtc.AddMinutes(2), actorId);

        Assert.Equal(5m, reservation.QuantityInBaseUnit);
        Assert.Equal(InventoryReservationStatus.Released, reservation.Status);
        Assert.Equal("Order cancelled", reservation.ReleaseReason);
        Assert.Throws<InvalidOperationException>(() => reservation.Increase(1m, AllocatedAtUtc.AddMinutes(3), actorId));
    }
}
