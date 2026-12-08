# Feature: Lot-Aware Stock Consultation

## Status

Implemented on `features/lot-stock-consultation` (stacked on `features/form-error-visibility` and `features/lot-traceability`); pending review, manual acceptance testing, and merge after the branches below it.

## Goal

Let a manager answer both "how much of this product do I have?" and "which lots, expiring when?" from the existing Stock page, with an available quantity that matches what sales allocation can actually reserve.

## Scope

- A **By product** view (default) on the Stock page: one row per product and warehouse, totalled across lots.
- A **By lot** view: one row per physical balance (lot or non-lot), with lot number, expiry date, and expiry status.
- An expiry-aware available quantity shared by the Stock page, the sales-order availability lookup, and allocation.
- Lot-view filters: search by lot number in addition to SKU/name, and expiry status.
- A drill-down from a product row to the lot view filtered to that product and warehouse.

## Out of Scope

- A lot master or traceability page (receipt-to-shipment history, recalls); planned with Phase 7.2.
- Configurable expiring-soon window, quality holds, or quarantine status.
- Changing what physical operations may do with expired stock: write-off, transfer, and cycle count still work on expired lots.

## Business Rules

1. A lot is **expired** when its expiry date is before today (UTC). A lot expiring today is still usable.
2. A lot is **expiring soon** when it is not expired and expires within 30 days (`InventoryLotRules.ExpiringSoonDays`).
3. Expiry status is `NoExpiry` for a lot without an expiry date, otherwise `Expired`, `ExpiringSoon`, or `Valid`. A non-lot balance has no expiry status.
4. **Available** = on hand − active reservations for every non-expired balance; an expired balance contributes 0. Product totals sum the per-balance values.
5. The product view also shows **Expired** = on hand held in expired lots, so on hand, reserved, expired, and available explain each other.
6. Sales-order availability and allocation use rule 4. Inventory issue guards (adjustment, transfer, cycle count) keep using on hand − reserved, so expired stock can still be written off or moved.
7. Search, filters, and pagination stay server-side. The selected view is URL state but is not a filter: clearing filters keeps the view.
8. Lot-only filters (expiry status) apply only to the lot view.

## Data Model Changes

None. The views read existing balances, lots, and reservations.

## API Requirements

`GET /api/inventory/overview` gains:

- `view`: `Product` (default) or `Lot`.
- `productId`: exact product filter, used by the drill-down.
- `expiryStatus`: `Expired`, `ExpiringSoon`, `Valid`, or `NoExpiry` (lot view).
- `search` also matches lot numbers in the lot view.

Each item adds `expiredQuantity`, `lotCount` (product view), `lotExpiresOn`, and `expiryStatus` (lot view). Existing fields are unchanged.

## Frontend Requirements

- A `By product | By lot` segmented switch on the Stock page, stored as the `view` query parameter.
- Product view columns: product, warehouse, lots, on hand, reserved, expired, available, unit, status, updated, actions (`View lots`, `View history`).
- Lot view columns: product, warehouse, lot, expiry date, expiry status tag, on hand, reserved, available, unit, status, updated, history action.
- The expiry-status filter is shown only in the lot view. All text is translated in English and French.
- Loading, empty, error, and populated states are unchanged.

## Acceptance Criteria

### Scenario 1 — Product totals

Given a lot-controlled product with three lots in one warehouse, the product view shows one row whose on hand is the sum of the lots, and the lot count is 3.

### Scenario 2 — Expired stock is not available

Given one expired lot of 10 and one valid lot of 5 with 2 reserved, the product view shows on hand 15, reserved 2, expired 10, available 3; the expired lot row in the lot view shows available 0 and an `Expired` tag; sales-order availability returns 3.

### Scenario 3 — Lot filters and drill-down

Searching a lot number in the lot view returns only that lot; the `Expired` status filter returns only expired lots; `View lots` opens the lot view filtered to that product and warehouse.

## Unit Tests

- Expiry status classification, including the today and 30-day boundaries.

## Integration Tests

- Product view aggregation, expired quantity, and expiry-aware available.
- Lot view expiry date/status, lot-number search, expiry-status filter, and product filter.
- Sales-order availability excludes expired lots.

## Frontend Tests

- The view switch updates the URL and shows the matching columns.
- The `View lots` action links to the lot view filtered to the product and warehouse.

## Manual Test Checklist

- Receive a product in an expired lot, a lot expiring within 30 days, and a later lot; allocate part of the later lot.
- Check the product view totals and the lot view tags and available quantities.
- Filter by lot number and expiry status; clear filters and confirm the view is kept.
- Confirm a non-lot product shows the same values in both views.

## Definition of Done

- Backend unit and integration tests pass.
- Frontend lint, build, and tests pass.
- English and French translations are complete.
