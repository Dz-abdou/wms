# Feature: Sales-Order Allocation

## Status

Implemented on `features/sales-order-allocation`; pending review, manual acceptance testing, and merge.

## Goal

Turn submitted demand into an explicit, atomic reservation of stock at the sales order's fulfilment warehouse, without yet creating pick tasks or stock movements.

## Included

- An explicit Allocate action for submitted and partially allocated sales orders.
- Active inventory reservations per sales-order line, product, and fulfilment warehouse.
- Current available quantity calculated as on hand minus all active reservations.
- Full allocation changes the sales order to `Allocated`; a non-zero incomplete allocation changes it to `PartiallyAllocated`.
- A repeated allocation attempts to reserve only each line's remaining quantity.
- Cancelling an allocated or partially allocated order releases its active reservations in the same transaction.
- A controlled Release allocation action releases active reservations without cancelling the sales order and returns it to Submitted.
- An Inventory Allocations consultation page shows active reservations with warehouse, product, allocated quantity, customer, source business-object type, and source document number.
- Optimistic concurrency on the affected inventory balances and sales order, localized errors, list/detail status display, and allocation detail per line.

## Explicitly Excluded

- Pick tasks, bins/locations, waves, packing, carriers, shipment documents, inventory movements, and shipment confirmation.
- Editing or changing allocated order lines through a controlled change workflow.
- Reservation expiry, configurable allocation policy, prioritization, and commercial pricing.

## Business Rules

1. Only a submitted or partially allocated order may be allocated. Draft, fully allocated, and cancelled orders cannot be allocated.
2. A reservation quantity is in the product base UoM and must be positive. One reservation record is retained per sales-order line and accumulates further partial allocations.
3. Available quantity is `InventoryBalance.Quantity - sum(active reservation quantities)` for the same product and warehouse.
4. Allocation reserves the minimum of a line's unreserved quantity and current available quantity. If no line can reserve any additional quantity, the command fails with a clear insufficient-availability error and leaves the order unchanged.
5. Updating each affected balance's concurrency token during allocation ensures two competing allocations cannot both reserve the same stock. The losing request receives a conflict and must reload.
6. An order is `Allocated` only when every line is fully reserved; otherwise it is `PartiallyAllocated`. A status-history entry is written for each status change.
7. Cancellation from Submitted, PartiallyAllocated, or Allocated releases active reservations atomically before recording Cancelled.
8. Reservations do not create inventory movements and do not reduce on-hand stock. Shipment confirmation will do that in a later slice.
9. Releasing an allocation is allowed only from PartiallyAllocated or Allocated. It releases every active reservation, returns the order to Submitted, records a status-history reason, and preserves physical stock. A later allocation reactivates the line's released reservation record with the newly reserved quantity instead of creating a second record.
10. The allocation consultation shows active reservations only. It is designed around business-object type/code so future allocation sources can be added without changing its user-facing purpose.

## Lifecycle

```text
Draft → Submitted → PartiallyAllocated → Allocated
                 ↘ Cancelled              ↘ Cancelled
Submitted ────────────────────────────────→ Allocated
PartiallyAllocated / Allocated ───────────→ Submitted (release allocation)
```

## Acceptance Criteria

1. Allocating a submitted order creates reservations at its fulfilment warehouse and no other order can reserve the same available stock.
2. Partial allocation shows reserved, remaining, and shortage quantities per line; a later Allocate action can reserve newly available stock.
3. A cancellation releases all active reservations and restores availability without changing on-hand inventory or adding an inventory movement.
4. Stale concurrent allocation is rejected without duplicate or over-reservation.
5. The UI presents clear translated state, allocation amounts, actions, errors, loading, and success states in English and French.
6. The allocation consultation shows the warehouse, product, allocated base quantity/UoM, customer, source business object, and clickable source document number.

## Migration and Tests

The existing reservation migration remains sufficient; this extension changes no persistence model. Unit tests cover status and reservation invariants; PostgreSQL integration tests cover atomic allocation, partial allocation, cancellation release, manual deallocation, re-allocation after release, availability net of other orders' reservations, consultation, and concurrency.
