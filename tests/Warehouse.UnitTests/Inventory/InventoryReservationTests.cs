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

    [Fact]
    public void Released_reservation_can_be_reactivated_with_a_new_quantity()
    {
        var actorId = Guid.NewGuid();
        var reservation = InventoryReservation.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 5m, AllocatedAtUtc, actorId);
        reservation.Release("Allocation released manually.", AllocatedAtUtc.AddMinutes(1), actorId);
        var reactivatedAtUtc = AllocatedAtUtc.AddMinutes(2);

        reservation.Reactivate(3m, reactivatedAtUtc, actorId);

        Assert.Equal(InventoryReservationStatus.Active, reservation.Status);
        Assert.Equal(3m, reservation.QuantityInBaseUnit);
        Assert.Equal(reactivatedAtUtc, reservation.AllocatedAtUtc);
        Assert.Null(reservation.ReleasedAtUtc);
        Assert.Null(reservation.ReleaseReason);
    }

    [Fact]
    public void Active_reservation_cannot_be_reactivated()
    {
        var actorId = Guid.NewGuid();
        var reservation = InventoryReservation.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 5m, AllocatedAtUtc, actorId);

        Assert.Throws<InvalidOperationException>(() => reservation.Reactivate(1m, AllocatedAtUtc.AddMinutes(1), actorId));
    }
}
