using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Warehouse.Domain.Inventory;
using Warehouse.Domain.Products;

namespace Warehouse.Infrastructure.Inventory;

public sealed class InventoryLotConfiguration : IEntityTypeConfiguration<InventoryLot>
{
    public void Configure(EntityTypeBuilder<InventoryLot> builder)
    {
        builder.ToTable("InventoryLots", table =>
            table.HasCheckConstraint("CK_InventoryLots_Number_NotBlank", "btrim(\"Number\") <> ''"));
        builder.HasKey(lot => lot.Id);
        builder.Property(lot => lot.ProductId).HasColumnType("uuid").IsRequired();
        builder.Property(lot => lot.Number).HasMaxLength(InventoryLotRules.MaxNumberLength).IsRequired();
        builder.Property(lot => lot.ExpiresOn).HasColumnType("date");
        builder.Property(lot => lot.CreatedByUserId).HasColumnType("uuid");
        builder.Property(lot => lot.UpdatedByUserId).HasColumnType("uuid");
        builder.Property(lot => lot.CreatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(lot => lot.UpdatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.HasIndex(lot => new { lot.ProductId, lot.Number }).IsUnique();
        builder.HasIndex(lot => new { lot.ProductId, lot.ExpiresOn });
        builder.HasOne<Product>().WithMany().HasForeignKey(lot => lot.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}
