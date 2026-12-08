# Feature: Lot Traceability and FEFO Allocation

## Status

Implemented on `features/lot-traceability` (stacked on `features/sales-order-allocation`); pending migration review, manual acceptance testing, and merge after the allocation slice.

## Goal

Support optional product-level lot traceability from receipt through inventory operations and sales-order allocation, without changing the behaviour of products that do not require lots.

## Included

- Product control modes: `None`, `Lot`, and `LotAndExpiry`.
- A product-scoped lot master with an immutable normalized lot number and optional expiry date.
- Lot-scoped on-hand balances, inventory movements, operational lines, and reservations.
- Receipt-time lot capture; a lot-controlled product must never receive, move, count, adjust, reserve, or issue stock without an appropriate lot.
- FEFO (first expiry, first out) hard allocation for lot-controlled products. Lots without an expiry date follow their first-receipt timestamp and stable lot number.
- Concurrency protection over each touched lot balance, including allocation, release, receipt, adjustment, cycle count, and transfer.

## Explicitly Excluded

- Serial-number tracking.
- Bins/locations, picking, shipment confirmation, recalls, quarantine, or quality-status workflows.
- Backfilling legacy on-hand stock into lots. Existing development balances remain usable only for products with `LotControlMode.None`.

## Business Rules

1. A lot number is unique per product and is immutable once used. Expiry may be added when missing but may never be changed to a different date.
2. `Lot` products require a lot number; `LotAndExpiry` products also require an expiry date. `None` products must not carry a lot.
3. A physical balance is identified by product, warehouse, and optional lot. Available quantity is calculated per lot as on-hand minus active reservations, and aggregated only for product-level consultations.
4. All inventory movements record the selected lot when the product is lot-controlled. Transfers retain the same lot between source and destination.
5. Sales allocation is hard: a reservation is tied to a specific lot. A sales-order line may therefore have multiple reservations.
6. Allocation excludes expired lots and selects eligible lots in FEFO order. A competing transaction updates the same balance concurrency tokens; stale allocations fail atomically and require reload.
7. A release returns capacity to the same lot reservations; it does not change physical on-hand stock or create a movement. A later allocation of the same line and lot reactivates that released reservation instead of creating another record.

## Acceptance Criteria

1. Users can configure lot control on a product and see it on product views.
2. Receipt and stock-operation forms require the correct lot details for lot-controlled products and show localized field errors.
3. Movement history and stock lists identify lots, while product-level totals remain correct.
4. An allocated sales order exposes the actual lot allocations. Expired lots are never allocated.
5. Concurrent allocation or a competing stock change cannot over-reserve a lot or leave partial work committed.
6. Non-lot products continue to work through the existing stock workflows unchanged.

## Migration and Tests

Persistence changes are in the manually generated migrations `AddLotTraceabilityFoundation` and `AddLotScopedInventory`. The reservation uniqueness key becomes sales order, line, and lot.

- Unit tests cover lot number normalization, expiry rules, and reservation reactivation.
- PostgreSQL integration tests cover FEFO allocation across lots with expired lots skipped, lot allocations returned on the sales-order line, re-allocation of the same lot after release, and the lot requirement for inbound stock of a lot-controlled product.
- Existing receiving, adjustment, cycle-count, transfer, and allocation integration tests run unchanged for non-lot products.
- Frontend tests cover the receiving, cycle-count, and transfer forms with non-lot products; the sales-order detail page shows allocated lots per line.
