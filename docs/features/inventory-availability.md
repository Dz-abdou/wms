# Feature: Inventory Availability Guardrail

## Status

Implemented on features/sales-order-allocation; pending review, acceptance testing, and merge with the sales-order allocation slice.

## Goal

Make available stock a reliable operational quantity after sales-order reservations exist, and ensure no stock-changing workflow can consume inventory that has already been allocated.

## Included

- A derived inventory position for every product and warehouse:
  - **On hand**: the physical InventoryBalance.Quantity.
  - **Reserved**: the sum of active InventoryReservation quantities.
  - **Available**: max(0, on hand - reserved).
- A shared inventory-stock application service with the only two physical balance operations:
  - **Receive** increases on-hand stock.
  - **Issue** decreases on-hand stock only after checking available stock.
- Routing goods receipts, manual adjustment increases/decreases, transfer destination/source movements, and positive/negative cycle-count variances through those operations.
- Reservation-aware availability in the inventory overview, sales-order availability lookup, and transfer source candidate.
- Detailed field validation for insufficient stock, including on-hand, reserved, and available quantities.
- English and French inventory overview and validation copy.

## Explicitly Excluded

- Persisting an independent available-quantity column. It would duplicate mutable data and could drift from balances or reservations.
- Picking, shipment confirmation, shortage handling, reservation expiry, lot/bin allocation, or release/reallocation workflows other than cancellation.
- Changing the inventory ledger model: every successful physical quantity change still creates its existing inventory movement.

## Business Rules

1. InventoryBalance.Quantity remains the single persisted physical on-hand balance.
2. Available quantity is always calculated from the current on-hand balance and active reservations for the same product and warehouse.
3. Only the shared Receive operation may increase on-hand stock. Only the shared Issue operation may reduce it.
4. Every existing and future physical stock-changing workflow must call Receive or Issue; it must not call InventoryBalance.ApplyAdjustment directly.
5. Issue rejects a request above available quantity, even when on-hand quantity alone would be sufficient. The API returns a validation error on the relevant line quantity with stable code inventory.insufficient_stock.
6. An outbound transfer and a negative cycle-count variance are issues. An inbound transfer, goods receipt, positive adjustment, and positive count variance are receipts.
7. A cycle count records the physical system quantity, not available quantity. A count that would reduce on-hand below active reservations is rejected and must be resolved through an appropriate reservation/shortage workflow.
8. Reservation creation, release, and physical issues continue to update the balance concurrency token so competing operations cannot silently overcommit stock.

## Acceptance Criteria

1. Inventory overview displays on-hand, reserved, and available quantities per product and warehouse.
2. Sales-order allocation and transfer candidates show the same derived available quantity.
3. A manual outbound adjustment, transfer, or negative count cannot consume stock reserved by a sales order.
4. Inbound operations increase on-hand stock and, therefore, available stock.
5. An insufficient-stock field error tells the user the on-hand, reserved, and available quantities in the affected warehouse.
6. Backend integration tests prove a reserved quantity cannot be adjusted out and no partial movement is persisted.

## Migration and Tests

No database migration is required: availability is a derived read model and the persistent balance/reservation schema is unchanged. Run unit tests, PostgreSQL integration tests, frontend tests, linting, formatting, and the frontend production build before merge.
