# Implementation Roadmap

## How to Use This Roadmap

This is the authoritative sequence of implementation phases. Read it with [the Operational WMS Enhancement Plan](OPERATIONAL_WMS_PLAN.md), which supplies the business rules, fields, relationships, screens, and operational rationale that each roadmap phase must satisfy. The feature specification in `docs/features/` then narrows one approved vertical slice into implementation-ready acceptance criteria.

Do not treat the operational plan as permission to implement multiple phases at once. Follow the development workflow: inspect the existing code, create or refresh the next feature specification, agree scope, then complete one branch/PR before moving on.

## Transactional Screen Standard

Every future business document or multi-line warehouse operation must be designed as a complete workflow from the beginning; do not first ship stacked repeated form fields and plan a table conversion later.

- A document create/edit screen uses a small header form for shared data, followed by an editable Ant Design Table for its lines. `Form.List` remains the form-state owner; table cells contain the relevant Ant Design input controls.
- A document detail screen uses the same conceptual layout: read-only header/summary, read-only line table, totals where commercial values apply, and a status/history timeline when the document changes state.
- Every master-detail document detail page follows the Purchase Order detail pattern: the shared detail layout, summary, then the line table directly in the page content. Do not add a redundant generic card or a `Lines` heading around that table; use a separate card only when it contains a distinct business section such as totals, history, or exceptions.
- The first column of every master-detail line table is the stable one-based **Line number** (`#`). It is shown on create/edit and read-only detail pages for purchase orders, goods receipts, adjustments, cycle counts, transfers, sales orders, picks, shipments, and later document types. A document list may show the aggregate **Line count** instead.
- The editable table must show the user-input fields plus the operational context needed to make a safe decision: product/reference, UoM, available or outstanding quantity when relevant, price/currency/line amount when relevant, and an explicit remove action. Derived values are read-only.
- The shared editable-table component must provide its add-row action inside the table as a full-width footer row with an accessible `+ Add line` control. Keep each data row's action column reserved for row-specific actions such as Remove; do not place a separate add button beneath the table or repeat add controls on every row.
- Validate a selected line against its applicable master-data constraints before submission (for example MOQ, available quantity, permitted UoM, or outstanding quantity). The API remains authoritative and must return any revalidation failure as a 4xx validation Problem Details response keyed to the exact nested field (for example `Lines[2].Quantity`), with a stable field error code. The frontend must translate that code and display it on the corresponding table cell rather than only showing a generic notification.
- Repeated packaging/UoM conversion records use a small editable table as soon as there can be more than one conversion.
- Every create/edit page uses the shared end-of-form action bar: Cancel returns to the safe list/detail route on the left and the primary Create/Save action is on the right. Do not leave a submit button floating independently in a form or rely only on a header action for a multi-field form.
- A multi-line inventory-changing operation must have one backend command that validates and persists every line in one database transaction. Never implement a batch UI by issuing one adjustment request per row. The command must create the required inventory movement for every committed line and fail without partial stock changes.
- For a batch stock adjustment, the header owns reason, optional reference/note, actor and timestamp; the lines own product, warehouse/location where applicable, direction, UoM, and quantity. The API must reject or explicitly consolidate duplicate product/warehouse lines and validate the final projected balance.
- New feature specifications must name the table columns, derived values, header fields, empty/loading/error states, responsive horizontal-scroll behavior, validation rules, and frontend/API tests before implementation starts.

## Business Identifier and Document-Numbering Standard

Every feature specification must classify its identifiers before implementation. A UUID remains the technical primary key; it is not a user-facing business identifier.

| Record kind | Required identifier rule | Examples |
| --- | --- | --- |
| Master data | A required, immutable-after-use business `Code`, unique within its documented scope, plus a required readable `Name`/designation. | Product code/SKU, warehouse code, supplier code, customer code, category code, currency code. |
| Operational document | A required, immutable, system-generated `Number`, unique within its documented scope. It is generated at the document's creation or posting boundary, not typed as a substitute for a code. | `PO-2026-000001`, `GR-2026-000001`, future adjustment/count/transfer/sales-order/shipment numbers. |
| External reference | An optional, non-unique `ExternalReference`/`Reference` supplied by a user or external party. It never replaces the document number. | Supplier delivery note, customer reference, paper-form or incident reference. |
| Child line | A stable, one-based `LineNumber`, unique within its parent. | Purchase-order, receipt, adjustment, count, transfer, and future outbound lines. |
| Join/detail record | No separate business code unless a documented integration or business rule needs one. Use the parent context and its UUID internally. | Supplier catalogue item, customer contact, customer address, document-line snapshots. |

- Keep `Name` as the domain-property convention; use the appropriate localized display label, such as **Name** or **Désignation**. Legal/trading names remain the exception for legal entities. Do not rename database fields merely to change a UI label.
- Existing `Product.Sku` is the product business code. The UI must label it consistently as **Product code / SKU** rather than introducing another product-code field.
- Master-data codes are manually entered and required by default. An automatic master-code policy needs an explicit business or integration reason; it is not the default.
- Document numbers are automatic and immutable by default. A manual override may be enabled only per document type through a documented policy, with duplicate validation and audit information.
- A generated number must be concurrency-safe and unique. Do not promise gap-free numbering for ordinary WMS documents; generate as late as practical in the successful persistence transaction. Statutory/fiscal numbering is a separate, explicitly scoped future requirement.

### Planned Cross-Cutting Slice — Identifier and Document Numbering Foundation

Complete this slice after Customer management is merged and before Sales Orders begin. It replaces one-off document-sequence implementations with a shared, deliberately small numbering foundation; it does not attempt to reproduce every multi-company/legislation feature of a full ERP counter engine.

- Introduce a `DocumentNumberDefinition` for each supported document type: stable code, localized description, prefix/template, digit count, reset period, active state, and manual-entry policy.
- Introduce a transactional `DocumentNumberSeries` keyed by definition, reset period, and the future scope context (global now; company/site later). Its unique constraint and concurrency strategy must make duplicate allocation impossible.
- Add a single `DocumentNumberService` used by all document commands. It allocates the number inside the persistence transaction and returns a stable validation/configuration error when an active definition is unavailable or exhausted.
- Migrate Purchase Orders and Goods Receipts from their hard-coded sequence entities to the shared service without changing their existing visible number formats unless a reviewed definition says otherwise.
- Add required unique automatic `Number` fields to Inventory Adjustments, Cycle Counts, and Inventory Transfers. Preserve their current optional `Reference` as an external reference, not a replacement number.
- Add required database constraints and API/frontend contracts for document numbers; display the generated number in list, detail, movement-history, and related-document contexts.
- Establish definitions for future `SO` (Sales Order), `SH` (Shipment), customer return, supplier return, and other document types before those features are built. Every new business object must apply the identifier table above in its feature specification.
- Cover allocation under concurrent creation, uniqueness, reset-period behaviour, missing/inactive definitions, manual-override policy, and failed-transaction/gap semantics with unit and PostgreSQL integration tests. Frontend tests cover read-only generated numbers and localized configuration/validation failures.

## Application UI/UX Standard

Every authenticated screen must use the shared application layout and one of the shared page layouts below. A feature may add business-specific content, but it must not invent a competing header, action placement, return path, feedback state, or table/form structure.

| Screen type | Required structure |
|---|---|
| List | Page heading with title/subtitle, contextual primary `New` action when creation is permitted, optional filter toolbar, then loading/empty/error/populated table states. |
| Create/edit | A visible `Back to …` link above the heading, title and optional context, grouped form content, then the shared end-of-form Cancel/Create or Save action bar. |
| Read-only detail | A visible `Back to …` link, title with status where applicable, a right-aligned contextual action area, summary content, then related read-only tables/timeline sections. |
| Ledger/history | Read-only list/filter/detail links. It never presents a primary action that implies a ledger row can be created directly. |

- Return controls use an explicit safe route, not `navigate(-1)`. When a user enters a detail or form from a list, preserve the list path and query string as the return destination; a direct URL or refresh falls back to the feature list. Warn before abandoning a dirty form.
- Use exactly one primary page action. On a list it is always the shared `New` action; the page title supplies the object context. Secondary actions are neutral; destructive or irreversible actions require confirmation and must not visually compete with the primary action.
- Use shared page-layout/action components rather than a `<Link>` nested inside a `<Button>`. All navigation targets and visible copy remain centralized and localized.
- Lists with filters must keep filter state in URL query parameters where practical, so return links, refresh, and sharing preserve the user context. Every list and selector needs clear loading, empty, error, and populated states.
- List search and filters are always server-side and applied before pagination. The shared list layout owns the URL-backed query state and presentation; feature APIs own allowed filter names and request serialization. Do not use Ant Design's in-memory table filtering for paged operational data.
- Every list must deliberately name only manager-relevant searchable fields and filters: search covers its primary identifiers, while columns expose compact filters only for meaningful status, relationship, type, currency, or date decisions. Do not add a filter merely because a column exists.
- Keep navigation grouped by business area. It must remain usable at narrower widths; future items extend the group rather than adding a new ungrouped top-level action.
- Shared theme tokens own common colour, spacing, typography, border, and responsive layout decisions. Feature CSS may only cover behaviour that is genuinely feature-specific.
- A form that fails validation must bring its first invalid field into view and focus it, including a field in a table column hidden behind horizontal scroll. This applies to client-side rules and to server field errors. It is enforced centrally by the application form configuration and the shared server-field-error helper; a feature must not disable it or display server field errors through another path.
- Every create and edit operation opens its own route-level page, including master data and administration records. Do not use a modal as a substitute for a create/edit page.
- A feature specification must name the page type, return target, action hierarchy, table/filter states, and any responsive behaviour before UI implementation begins. Frontend tests cover the shared behaviour when a new page type or interaction is introduced.

## Current Planning State

Supplier management, Purchase Order Operational Hardening, Goods Receipts, Inventory Control Operations, and Master-Detail Detail Normalization are complete. This includes operational PO snapshots/concurrency/status history, partial receiving, inventory overview, adjustment documents, movement history, cycle counts, inter-warehouse transfers, and consistent document detail pages.

Customer management, the Identifier and Document Numbering Foundation, and Sales Order capture are complete. The active branch is **Sales-Order Allocation**, delivering atomic warehouse reservations, partial-allocation visibility, and an availability guardrail before picking and shipping. Its scope and verification records are maintained in [sales-order-allocation.md](features/sales-order-allocation.md) and [inventory-availability.md](features/inventory-availability.md). Every future inventory-changing feature must use the shared Receive/Issue operations and must never mutate an inventory balance directly. Priority 5 master-data additions remain demand-driven and are not a prerequisite for this outbound slice.

The phase status must be updated when work begins or completes. A feature specification may say a slice is implemented on a branch; it is only complete after its documented verification and merge requirements are met.

## Phase 0 — Foundation

### Goal

Create a working backend, frontend, database and test environment.

### Deliverables

- .NET solution
- React TypeScript application
- PostgreSQL Docker service
- EF Core configuration
- Health endpoint
- Swagger
- Problem Details
- Serilog
- Backend unit and integration test projects
- Frontend test setup
- CI workflow
- Basic application layout

### Exit Criteria

- Backend builds.
- Frontend builds.
- PostgreSQL runs through Docker Compose.
- API can connect to PostgreSQL.
- Health check passes.
- One backend integration smoke test passes.
- One frontend component test passes.

---

## Phase 1 — Products

### Deliverables

- Create product
- Edit product
- View product
- Paginated product list
- Search by SKU or name
- Activate/deactivate product
- Unique SKU enforcement
- Backend and frontend validation

### Exit Criteria

- Product workflow works through UI and API.
- Duplicate SKU is rejected.
- Automated tests pass.

---

## Phase 1.1 — Localization and Error Contract

### Goal

Establish English/French localization and stable API error codes before another business feature adds more UI and error behavior.

### Deliverables

- English and French JSON locale resources.
- A frontend i18n provider and language selection/persistence.
- Translation keys for all existing Product UI states, forms, navigation, confirmation text, and validation messages.
- A standard API Problem Details extension named `code` for machine-readable errors.
- Field-level API validation error codes that the frontend maps to localized messages.
- Shared frontend error-feedback convention: keep lightweight client validation for UX, map server field errors inline, and show a translated notification only for non-field mutation failures.
- Product `404`, `409`, validation, and unexpected-error code mappings.
- Tests for English/French rendering and error-code translation.

### Exit Criteria

- Switching language changes all visible Product and shared-layout text without a page reload.
- The frontend never displays backend English/French error text as its primary user-facing message.
- Product API errors expose stable codes and the UI displays the matching English/French translation.
- Existing Product behavior and automated tests still pass.

---

## Phase 2 — Warehouses

### Deliverables

- Create warehouse
- Edit warehouse
- Paginated warehouse list
- Activate/deactivate warehouse
- Unique warehouse code

### Exit Criteria

- Warehouse workflow works through UI and API.
- Automated tests pass.

---


## Phase 2.1 — Authentication and RBAC

### Goal

Protect the application before inventory workflows introduce sensitive operational actions.

### Deliverables

- ASP.NET Core Identity with PostgreSQL persistence and GUID user IDs.
- JWT access-token authentication using `Microsoft.AspNetCore.Authentication.JwtBearer`.
- Rotating refresh tokens stored hashed server-side; refresh tokens are delivered in secure, HttpOnly cookies.
- Login, refresh, logout, and current-user endpoints.
- Initial roles: `admin`, `manager`, and `operator`.
- Role-based authorization policies applied to protected API endpoints.
- A bootstrap development administrator configured through development secrets/environment variables, never source code.
- Localized frontend login, session restoration, logout, protected routes, and access-denied handling.
- Unit, integration, and frontend tests for authentication and authorization boundaries.

### Security Rules

- Passwords are hashed only by ASP.NET Core Identity; they are never logged or returned.
- JWT signing keys, bootstrap credentials, and production connection strings come only from secrets/configuration.
- Access tokens are short-lived; refresh-token rotation revokes the previous token on use.
- The frontend does not infer permissions from display text: the backend remains the authorization authority.
- Every non-public endpoint requires an explicit authorization decision.

### Exit Criteria

- An anonymous request to a protected endpoint returns `401`.
- An authenticated user without the required role receives `403` with a stable API error code.
- Login, refresh, logout, expiration, and refresh-token reuse behavior are covered by automated tests.
- Products and Warehouses are protected by explicit policies before Inventory begins.

---

## Phase 2.2 — Shared Pagination Foundation

### Goal

Standardize list pagination before more business features add tables and filters.

### Deliverables

- A shared backend page request, default values, maximum page size, and validation.
- Continued use of the existing shared paged-result contract.
- A shared frontend helper for Ant Design Table pagination state and request mapping.
- Feature-local filters, sorting, query keys, endpoint paths, and table columns.
- Refactoring of Products and Warehouses to use the shared mechanics.
- Unit, integration, and frontend tests for pagination defaults, limits, and page changes.

### Guardrails

- Do not introduce a generic repository, generic CRUD service, or database abstraction.
- Do not force unrelated lists to use pagination when their data set is genuinely fixed and small.
- Keep feature-specific search/filter rules inside their feature.

### Exit Criteria

- Products and Warehouses keep their current paging behavior through the shared foundation.
- A new paginated feature can adopt the standard with minimal feature-specific code.
- Automated tests cover the shared boundaries and existing feature behavior.

---

## Phase 2.3 — Advanced Audit Foundation

### Goal

Add an opt-in, transaction-safe, property-level audit subsystem before Inventory introduces high-value operational records.

### Deliverables

- A shared `PersistentEntity` for common persistence metadata, plus explicit `[AuditEntity]`, `[AuditIgnore]`, and `[AuditDisabled]` opt-in controls. Persistent-entity inheritance alone must not create audit trails.
- Per-entity `<Table>_AuditTrails` mappings in the same PostgreSQL schema; no generic audit table or EF inheritance table.
- Audit rows containing generated audit ID, parent ID, database transaction timestamp, actor ID, action, property path, safely serialized old/new values, correlation ID, and optional reason.
- A two-phase save pipeline covering synchronous and asynchronous saves: update/delete diffs before parent persistence, creation snapshots after generated keys are final.
- Transaction handling that commits or rolls back parent and audit rows together, respects caller-owned transactions, and preserves `acceptAllChangesOnSuccess: false` semantics.
- `IAuditContext` implementations for HTTP, workers, CLI tools, and tests.
- One DI registration extension, default transactional table writer, profile provider, diff engine, event factory, and safe serializer. Additional sinks are explicit extensions, not implicit routing.
- On-demand audit-history query helpers; normal entity queries never eager-load audit trails.
- PostgreSQL integration tests for creation snapshots, updates, deletes, ignored/disabled rules, metadata, rollback, and asynchronous saves.

### Guardrails

- Audit only opted-in entities and properties; redact or ignore passwords, tokens, hashes, and protected/sensitive data.
- Validate GUID, composite-key, inheritance, owned-type, and shadow-property behavior before finalizing the mapping approach.
- Do not copy reference-project namespaces or types; reuse WMS conventions and clean-architecture boundaries.
- Do not replace inventory movements with audit trails.
- The developer generates and applies the required EF Core migration manually; Codex does not edit migrations or the model snapshot.

### Exit Criteria

- An explicitly opted-in entity produces correct, queryable per-entity history; Product and Warehouse remain non-audited until a documented business requirement opts them in.
- Parent data and audit rows are atomic for successful and failed saves.
- Creation snapshots use final database-generated keys.
- Audit context, correlation, and optional reason are retained without recording secrets.
- Unit, PostgreSQL integration, and frontend tests pass.

---

## Phase 3 — Inventory Foundation

### Deliverables

- Inventory balance per product and warehouse
- Manual positive adjustment
- Manual negative adjustment
- Inventory movement history
- Stock cannot become negative
- Transactional balance and movement update
- Optimistic concurrency handling

### Exit Criteria

- Every adjustment creates one movement.
- Failed adjustments modify nothing.
- Concurrent updates are handled safely.
- Automated tests pass.

---

## Phase 3.1 — Product Catalogue Enrichment

### Goal

Make product quantities unambiguous before purchase orders and goods receipts introduce operational stock.

### Deliverables

- Required base unit of measure (UoM), such as each, kilogram, litre, or metre.
- Product-specific UoM conversions, such as one carton containing 24 each.
- Optional net weight and gross weight with an explicit weight unit.
- Optional length, width, and height with an explicit dimension unit.
- Derived or stored volume with a documented calculation rule.
- Validation that stock movements, purchase-order lines, and receipt lines use valid product UoMs and conversions.

### Exit Criteria

- Every quantity used by operational inventory has a defined UoM.
- Product-specific conversion calculations are exact and covered by unit tests.
- Physical measurements remain optional, but retain both value and unit when supplied.
- API, persistence, and frontend tests pass.

---

## Phase 4 — Suppliers and Purchase Orders

### Deliverables

- Supplier management, including normalized supplier contacts and ordering/remittance, dispatch, and return addresses (matching the customer relationship model)
- Supplier product catalogue: a many-to-many supplier/product relationship with supplier-specific SKU, preferred-supplier selection, lead time, minimum order quantity, valid purchase unit, and price/currency history or effective price.
- Draft purchase order
- Purchase order lines
- Submit purchase order
- Purchase order details
- Purchase order status tracking

### Exit Criteria

- Valid purchase order can be created and submitted.
- Invalid quantities are rejected.
- Submitted orders cannot be freely changed.
- A purchase-order line can be validated against the selected supplier's catalogue; a product is not limited to one supplier.

---

## Phase 4.1 — Purchase Order Operational Hardening

### Goal

Make submitted purchase orders reliable inbound documents before goods receipts depend on them.

### Deliverables

- Human-readable, unique purchase-order number.
- Required destination warehouse, header currency, order date, buyer, and concurrency token.
- Optional expected delivery date, supplier reference, and notes.
- Immutable submitted-line snapshots for product/supplier identifiers, UoM conversion factor, quantities, price, currency, and line amount.
- Explicit status transition/history records for Draft, Submitted, PartiallyReceived, Received/Closed, and Cancelled.
- Purchase-order list and detail views with operational filtering, totals, and status timeline.
- Draft PO screen with a header form and editable line table showing catalogue item, product, supplier SKU, purchase UoM, MOQ, quantity, unit price, currency, line amount, and remove action.

### Exit Criteria

- Concurrent draft edits return a stable conflict rather than silently overwriting data.
- Submitted PO data remains correct after product conversion, supplier catalogue, or price changes.
- Each PO has one destination warehouse and one currency.

---

## Phase 5 — Goods Receipts

### Deliverables

- Receive purchase order partially
- Receive remaining quantities later
- Prevent over-receipt
- Update inventory
- Create inventory movements
- Complete purchase order when fully received
- Capture supplier delivery-note reference, receiver, and receipt timestamp.
- Record accepted and damaged/rejected quantity separately.
- Link every receipt inventory movement to its receipt and purchase-order line.
- Goods-receipt header form and editable receipt-line table; submit all lines through one atomic receipt command.

### Exit Criteria

- Partial and complete receipt workflows pass.
- Receipt and inventory changes are atomic.
- Automated tests pass.

---

## Phase 5.2 — Inventory Control Operations

### Deliverables

- Searchable inventory overview by product and warehouse.
- Mandatory adjustment reason and optional reference/note.
- Movement source-document references and human-readable document numbers.
- Adjustment-document header and editable multi-line adjustment table; persist all valid lines and their inventory movements atomically.
- Cycle-count and inter-warehouse transfer workflows.
- Warehouse-specific reorder point, safety stock, and reorder quantity when planning is introduced.

### Exit Criteria

- Stock adjustments are explainable from reason and source records.
- Transfers create linked out/in movements without changing total company stock.
- Inactive products and warehouses cannot be adjusted through the API.

---

## Phase 5.1 — Stock Allocation and Costing

### Goal

Add lot-aware stock allocation and inventory costing after goods receipts establish the layers from which stock can be issued.

### Deliverables

- Receipt lots or inventory cost layers with remaining quantity and unit cost.
- FIFO allocation for normal stock issue flows.
- FEFO allocation when an expiry date is tracked and the business enables it.
- Weighted-average cost (WAC, also called moving weighted-average cost) for inventory valuation.
- Explicit allocation and valuation-policy configuration; do not use LIFO unless a documented business or accounting requirement requires it.
- Allocation and cost-layer history linked to receipts, reservations, and shipments.

### Exit Criteria

- An issue or shipment allocates the configured eligible stock layers deterministically.
- FIFO and FEFO never allocate unavailable stock.
- Weighted-average cost is recalculated correctly after receipts and remains traceable.
- Automated tests cover allocation ordering, expiry handling, and costing calculations.

---


## Phase 6 — Customers and Sales Orders

### Deliverables

- Customer management with active/blocked state, contacts, and multiple shipping/billing addresses.
- Human-readable, unique sales-order numbers and customer/address snapshots.
- Draft sales order, line entry, submit/cancel workflow, actor/timestamp history, and optimistic concurrency.
- Product/UoM/conversion/quantity snapshots on submitted sales-order lines.
- Sales-order header form and editable order-line table with product, UoM, quantity, availability context, commercial values where enabled, and line total.
- Requested ship date, customer reference, delivery instructions, and optional commercial currency/pricing fields.
- Explicit states: Draft, Submitted, Allocated, PartiallyShipped, Shipped/Closed, and Cancelled.
- Searchable sales-order list and detail pages with customer, status, date, and fulfilment-progress filters.

### Exit Criteria

- A blocked customer cannot receive a new submitted sales order.
- A submitted order retains its selected shipping address, product/UoM conversion, and quantities when master data later changes.
- Concurrent draft changes return a stable conflict rather than overwriting another user's work.
- Automated domain, API/persistence, and frontend workflow tests pass.

---

## Phase 7 — Reservations and Shipping

### Deliverables

- Atomically reserve available stock by sales-order line and warehouse.
- Reject insufficient stock; allow controlled partial allocation only when the business policy permits it.
- Release reservation on cancellation, controlled order change, expiry, or authorised shortage handling.
- Pick-task workspace and exception/short-pick reasons.
- Shipment header/lines, carrier/service/tracking fields, customer-address snapshot, and print/export-ready detail.
- Confirm shipment, reduce inventory, release allocations, and create linked shipment movements in one transaction.
- Status history and read-only document timeline for reservation, picking, shipment, cancellation, and override events.

### Exit Criteria

- Reserved stock cannot be double allocated.
- Shipment updates all related records atomically.
- A cancelled or failed shipment cannot reduce inventory.
- Shipment and inventory movement records identify the source sales-order line and document number.
- Automated tests pass.

---

## Phase 7.1 — Operational Support

### Deliverables

- Company profile, default currency/time zone, and transactional document-number policies.
- Role-aware UI actions, user profile/session settings, and backend authorization policies for operational roles.
- Read-only operational history views; inventory movements remain the stock ledger.
- Dashboard queues for overdue inbound, pending receipts, low stock, allocation/picking backlog, and exceptions.
- Permission-aware CSV/export and print views for stable operational documents and lists.

### Exit Criteria

- Document numbers are unique under concurrent creation.
- Operational changes are explainable by source document, reason, actor, and timestamp.
- Dashboard figures link to the filtered underlying records.

---

## Phase 7.2 — Traceability and Returns (Conditional)

### Deliverables

- Per-product lot, expiry, serial, and quality-hold settings.
- Lot/serial capture at goods receipt and preservation through stock movement, allocation, and shipment.
- Supplier returns and customer return/RMA workflows with reason, disposition, and stock movements.
- FEFO allocation, recall/traceability reports, and bin locations only after the relevant input data is reliable.

### Exit Criteria

- Traceability can follow an enabled lot/serial from receipt through shipment or return.
- A return disposition always produces an auditable inventory outcome.
- Automated tests cover enabled traceability rules without burdening ordinary non-traceable products.

---

## Phase 8 — Enterprise Features

### Deliverables

- Audit logs
- Dashboard
- Low-stock view
- CSV export
- Demo data
- Deployment

## Recommended Feature Order

Do not work on the next item before the previous item meets its definition of done:

1. Foundation
2. Products
3. Warehouses
4. Authentication and RBAC
5. Shared list pagination
6. Audit and entity metadata foundation
7. Stock adjustments
8. Inventory history
9. Suppliers
10. Purchase orders
11. Goods receipts
12. Customers
13. Sales orders
14. Reservations
15. Shipping
16. Operational support and document control
17. Conditional traceability and returns
18. Dashboard and reporting
19. Deployment and documentation
