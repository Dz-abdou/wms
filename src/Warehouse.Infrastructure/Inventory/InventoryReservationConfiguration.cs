using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Warehouse.Domain.Inventory;
using Warehouse.Domain.Products;
using Warehouse.Domain.Sales;
using WarehouseEntity = Warehouse.Domain.Warehouses.Warehouse;

namespace Warehouse.Infrastructure.Inventory;

public sealed class InventoryReservationConfiguration : IEntityTypeConfiguration<InventoryReservation>
{
    public void Configure(EntityTypeBuilder<InventoryReservation> builder)
    {
        builder.ToTable("InventoryReservations", table =>
        {
            table.HasCheckConstraint("CK_InventoryReservations_Quantity_Positive", "\"QuantityInBaseUnit\" > 0");
            table.HasCheckConstraint("CK_InventoryReservations_Status_Valid", "\"Status\" IN (0, 1)");
        });
        builder.HasKey(reservation => reservation.Id);
        builder.Property(reservation => reservation.SalesOrderId).HasColumnType("uuid").IsRequired();
        builder.Property(reservation => reservation.SalesOrderLineId).HasColumnType("uuid").IsRequired();
        builder.Property(reservation => reservation.ProductId).HasColumnType("uuid").IsRequired();
        builder.Property(reservation => reservation.WarehouseId).HasColumnType("uuid").IsRequired();
        builder.Property(reservation => reservation.LotId).HasColumnType("uuid");
        builder.Property(reservation => reservation.QuantityInBaseUnit).HasPrecision(18, 6).IsRequired();
        builder.Property(reservation => reservation.Status).HasConversion<int>().IsRequired();
        builder.Property(reservation => reservation.AllocatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(reservation => reservation.ReleasedAtUtc).HasColumnType("timestamp with time zone");
        builder.Property(reservation => reservation.ReleaseReason).HasMaxLength(InventoryReservationRules.MaxReleaseReasonLength);
        builder.Property(reservation => reservation.CreatedByUserId).HasColumnType("uuid");
        builder.Property(reservation => reservation.UpdatedByUserId).HasColumnType("uuid");
        builder.Property(reservation => reservation.CreatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(reservation => reservation.UpdatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.HasIndex(reservation => new { reservation.SalesOrderId, reservation.SalesOrderLineId, reservation.LotId }).IsUnique();
        builder.HasIndex(reservation => new { reservation.ProductId, reservation.WarehouseId, reservation.LotId, reservation.Status });
        builder.HasOne<SalesOrder>().WithMany().HasForeignKey(reservation => reservation.SalesOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Product>().WithMany().HasForeignKey(reservation => reservation.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseEntity>().WithMany().HasForeignKey(reservation => reservation.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InventoryLot>().WithMany().HasForeignKey(reservation => reservation.LotId).OnDelete(DeleteBehavior.Restrict);
    }
}
