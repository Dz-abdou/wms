using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Warehouse.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddLotScopedInventory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_InventoryTransferLines_InventoryTransferId_ProductId",
                table: "InventoryTransferLines");

            migrationBuilder.DropIndex(
                name: "IX_InventoryReservations_ProductId_WarehouseId_Status",
                table: "InventoryReservations");

            migrationBuilder.DropIndex(
                name: "IX_InventoryReservations_SalesOrderId_SalesOrderLineId",
                table: "InventoryReservations");

            migrationBuilder.DropIndex(
                name: "IX_InventoryBalances_ProductId_WarehouseId",
                table: "InventoryBalances");

            migrationBuilder.DropIndex(
                name: "IX_CycleCountLines_CycleCountId_ProductId",
                table: "CycleCountLines");

            migrationBuilder.AddColumn<Guid>(
                name: "LotId",
                table: "InventoryTransferLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LotId",
                table: "InventoryReservations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LotId",
                table: "InventoryMovements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LotId",
                table: "InventoryBalances",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LotId",
                table: "GoodsReceiptLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LotId",
                table: "CycleCountLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransferLines_InventoryTransferId_ProductId_LotId",
                table: "InventoryTransferLines",
                columns: new[] { "InventoryTransferId", "ProductId", "LotId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransferLines_LotId",
                table: "InventoryTransferLines",
                column: "LotId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservations_LotId",
                table: "InventoryReservations",
                column: "LotId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservations_ProductId_WarehouseId_LotId_Status",
                table: "InventoryReservations",
                columns: new[] { "ProductId", "WarehouseId", "LotId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservations_SalesOrderId_SalesOrderLineId_LotId",
                table: "InventoryReservations",
                columns: new[] { "SalesOrderId", "SalesOrderLineId", "LotId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryMovements_LotId",
                table: "InventoryMovements",
                column: "LotId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryMovements_ProductId_WarehouseId_LotId_CreatedAtUtc",
                table: "InventoryMovements",
                columns: new[] { "ProductId", "WarehouseId", "LotId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryBalances_LotId",
                table: "InventoryBalances",
                column: "LotId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryBalances_ProductId_WarehouseId_LotId",
                table: "InventoryBalances",
                columns: new[] { "ProductId", "WarehouseId", "LotId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptLines_LotId",
                table: "GoodsReceiptLines",
                column: "LotId");

            migrationBuilder.CreateIndex(
                name: "IX_CycleCountLines_CycleCountId_ProductId_LotId",
                table: "CycleCountLines",
                columns: new[] { "CycleCountId", "ProductId", "LotId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CycleCountLines_LotId",
                table: "CycleCountLines",
                column: "LotId");

            migrationBuilder.AddForeignKey(
                name: "FK_CycleCountLines_InventoryLots_LotId",
                table: "CycleCountLines",
                column: "LotId",
                principalTable: "InventoryLots",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_GoodsReceiptLines_InventoryLots_LotId",
                table: "GoodsReceiptLines",
                column: "LotId",
                principalTable: "InventoryLots",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryBalances_InventoryLots_LotId",
                table: "InventoryBalances",
                column: "LotId",
                principalTable: "InventoryLots",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryMovements_InventoryLots_LotId",
                table: "InventoryMovements",
                column: "LotId",
                principalTable: "InventoryLots",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryReservations_InventoryLots_LotId",
                table: "InventoryReservations",
                column: "LotId",
                principalTable: "InventoryLots",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryTransferLines_InventoryLots_LotId",
                table: "InventoryTransferLines",
                column: "LotId",
                principalTable: "InventoryLots",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CycleCountLines_InventoryLots_LotId",
                table: "CycleCountLines");

            migrationBuilder.DropForeignKey(
                name: "FK_GoodsReceiptLines_InventoryLots_LotId",
                table: "GoodsReceiptLines");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryBalances_InventoryLots_LotId",
                table: "InventoryBalances");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryMovements_InventoryLots_LotId",
                table: "InventoryMovements");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryReservations_InventoryLots_LotId",
                table: "InventoryReservations");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryTransferLines_InventoryLots_LotId",
                table: "InventoryTransferLines");

            migrationBuilder.DropIndex(
                name: "IX_InventoryTransferLines_InventoryTransferId_ProductId_LotId",
                table: "InventoryTransferLines");

            migrationBuilder.DropIndex(
                name: "IX_InventoryTransferLines_LotId",
                table: "InventoryTransferLines");

            migrationBuilder.DropIndex(
                name: "IX_InventoryReservations_LotId",
                table: "InventoryReservations");

            migrationBuilder.DropIndex(
                name: "IX_InventoryReservations_ProductId_WarehouseId_LotId_Status",
                table: "InventoryReservations");

            migrationBuilder.DropIndex(
                name: "IX_InventoryReservations_SalesOrderId_SalesOrderLineId_LotId",
                table: "InventoryReservations");

            migrationBuilder.DropIndex(
                name: "IX_InventoryMovements_LotId",
                table: "InventoryMovements");

            migrationBuilder.DropIndex(
                name: "IX_InventoryMovements_ProductId_WarehouseId_LotId_CreatedAtUtc",
                table: "InventoryMovements");

            migrationBuilder.DropIndex(
                name: "IX_InventoryBalances_LotId",
                table: "InventoryBalances");

            migrationBuilder.DropIndex(
                name: "IX_InventoryBalances_ProductId_WarehouseId_LotId",
                table: "InventoryBalances");

            migrationBuilder.DropIndex(
                name: "IX_GoodsReceiptLines_LotId",
                table: "GoodsReceiptLines");

            migrationBuilder.DropIndex(
                name: "IX_CycleCountLines_CycleCountId_ProductId_LotId",
                table: "CycleCountLines");

            migrationBuilder.DropIndex(
                name: "IX_CycleCountLines_LotId",
                table: "CycleCountLines");

            migrationBuilder.DropColumn(
                name: "LotId",
                table: "InventoryTransferLines");

            migrationBuilder.DropColumn(
                name: "LotId",
                table: "InventoryReservations");

            migrationBuilder.DropColumn(
                name: "LotId",
                table: "InventoryMovements");

            migrationBuilder.DropColumn(
                name: "LotId",
                table: "InventoryBalances");

            migrationBuilder.DropColumn(
                name: "LotId",
                table: "GoodsReceiptLines");

            migrationBuilder.DropColumn(
                name: "LotId",
                table: "CycleCountLines");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransferLines_InventoryTransferId_ProductId",
                table: "InventoryTransferLines",
                columns: new[] { "InventoryTransferId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservations_ProductId_WarehouseId_Status",
                table: "InventoryReservations",
                columns: new[] { "ProductId", "WarehouseId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservations_SalesOrderId_SalesOrderLineId",
                table: "InventoryReservations",
                columns: new[] { "SalesOrderId", "SalesOrderLineId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryBalances_ProductId_WarehouseId",
                table: "InventoryBalances",
                columns: new[] { "ProductId", "WarehouseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CycleCountLines_CycleCountId_ProductId",
                table: "CycleCountLines",
                columns: new[] { "CycleCountId", "ProductId" },
                unique: true);
        }
    }
}
