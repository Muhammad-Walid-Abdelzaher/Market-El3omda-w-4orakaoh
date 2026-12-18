# Requirements status against the supplied workbook

The supplied workbook has 20 functional requirements and 15 non-functional requirements. It lists FR_01–FR_07 and FR_11–FR_23; FR_08–FR_10 are absent from the workbook. Status refers to the code in this handoff, not to a successful runtime acceptance test. Because the .NET SDK and the target SQL Server were unavailable in the preparation environment, every code path still requires a local build and database test.

## Functional requirements

| ID | Workbook requirement | Handoff status | Implementation and remaining limitation |
|---|---|---|---|
| FR_01 | Product Management | Partial | Owner/Manager can add/edit/deactivate products; product/category lists and category CRUD exist. Physical delete is intentionally avoided to preserve sales history. |
| FR_02 | Inventory Tracking | Implemented (core) | SQL Server stores total stock; shelf quantity is separately recorded. SQL Server remains authoritative. Runtime verification pending. |
| FR_03 | Barcode Scanning | Partial | MVC POS uses a barcode lookup action and cart workflow. Real scanner/browser latency testing remains. |
| FR_04 | Checkout (POS) | Implemented (core) | Cart and checkout validate products and stock; guarded deductions, sale rows, sale items and stock movements run in one SQL transaction. |
| FR_05 | Payment Processing | Partial | Cash/card selection is recorded. No real bank/acquirer/payment terminal integration or external payment confirmation exists. |
| FR_06 | Auto Stock Decrement | Implemented (core) | Stock decrement occurs only inside successful checkout transaction; failure rolls back. |
| FR_07 | Receipt Generation | Partial | Printable receipt contains items, totals, date and cashier. Tax invoice compliance and digital delivery are not implemented/verified. |
| FR_11 | Database Independence | Implemented (boundary) | StockVision analysis/review never updates SQL Server inventory quantities. |
| FR_12 | Low-Shelf Warning | Partial | Alert checker creates a warning from staff-recorded `quantity_on_shelf` and product/category threshold. It is manual, not a live camera event. Unknown shelf quantity is skipped. |
| FR_13 | Out-of-Shelf Alert | Partial | Critical alert is generated only when the recorded shelf quantity is zero. AI does not infer empty shelves or gaps. |
| FR_14 | Storage Cross-Check | Implemented (manual workflow) | Alert message checks total stock: positive total stock recommends restocking from storage; zero total stock recommends a purchase order. Staff must act. |
| FR_15 | Alert Management | Implemented (basic) | Staff can acknowledge and resolve alerts; acknowledgement/resolution timestamps and user are recorded, and audit entries are written. |
| FR_16 | Configurable Thresholds | Implemented (basic) | Owner/Manager can configure a per-product or per-category warning quantity. Product threshold takes precedence, then category, then product minimum stock level. |
| FR_17 | Supplier & Supply Tracking | Partial | Supplier directory and purchase order create/receive/cancel workflows exist. The basic UI creates one product line per purchase order; partial receiving and supplier invoice matching are not implemented. |
| FR_18 | Returns & Refunds | Partial | Returns link to original sale item, prevent returning more than sold quantity, record refund method/amount and optionally restore stock. No external payment refund API exists. |
| FR_19 | Sales Reports | Partial | Date/cashier sales filters, CSV export, top sellers, slow movers and daily sales totals exist. Week/month summaries and interactive charts remain. |
| FR_20 | Inventory Reports | Partial | Inventory report and CSV export exist. Native PDF/XLSX and a dedicated restock-history export remain. |
| FR_21 | Analytics Dashboard | Partial | Dashboard KPIs plus analytics queries for top sellers, slow movers and daily sales. Interactive visual charts remain. |
| FR_22 | Authentication & Roles | Implemented (source) | ASP.NET Core Identity, password hashing, first-owner registration and Owner/Manager/Cashier/StockStaff role authorization are included. Requires the additive Identity SQL script and runtime security tests. |
| FR_23 | Audit Log | Partial | Audit records cover key product/category/inventory/POS/alert/purchase/return/AI review actions. Not every read or mutation is logged; retention/immutability controls remain. |

## Non-functional requirements

| ID | Workbook requirement | Handoff status | Notes |
|---|---|---|---|
| NFR_01 | Barcode scan within 1 second | Not verified | Requires real scanner, SQL Server and load testing. |
| NFR_02 | Shelf alerts within 30 seconds | Not satisfied | Alert refresh is staff-triggered; no camera event pipeline or background scheduler. |
| NFR_04 | Multiple cameras/terminals/branches | Partial | Shelf location can be recorded; branch tenancy and terminal management are not implemented. |
| NFR_05 | Hashed passwords and encrypted traffic | Partial | Identity hashes passwords. Production TLS/certificate configuration and SQL Server encryption must be configured and verified. |
| NFR_06 | Least-privilege role access | Implemented (source) | Role policies are applied to MVC controllers/actions. Verify the permission matrix with test accounts before deployment. |
| NFR_07 | Sale and stock decrement atomic | Implemented (core) | Checkout uses a SQL Server transaction and guarded quantity updates. Runtime concurrency testing remains. |
| NFR_08 | Daily backups and tested restore | Not implemented | Must be configured operationally in SQL Server and restore-tested. |
| NFR_09 | 99.5% availability | Not verified | Requires production monitoring, infrastructure and uptime evidence. |
| NFR_10 | Cashier usability/training | Not verified | Requires usability testing with store staff. |
| NFR_11 | Arabic/English and RTL | Partial | Culture cookie and RTL document direction are included; most UI labels and messages still need Arabic resource translations. |
| NFR_12 | Distinct visual/audible alerts | Partial | Severity and alert type are displayed; audio notification is not implemented. |
| NFR_13 | Modular code and documentation | Implemented (baseline) | Controllers, services, data, models, views, SQL scripts and documentation are separated. Further automated tests are needed. |
| NFR_14 | Windows/Linux with SQL Server | Partial | .NET 10 and SQL Server provider are cross-platform; included LocalDB connection is Windows-specific. Linux deployment must use a reachable SQL Server instance and be tested. |
| NFR_15 | Local tax/invoice compliance | Not verified | Receipt is operational only. Confirm current Egyptian tax/e-invoice requirements with authoritative sources and an accountant before production. |
| NFR_16 | No customer face storage | Not satisfied | Shelf-only operator confirmation is not face detection/anonymization. Python service image retention must be reviewed; do not upload customer-facing footage until privacy controls are implemented. |

## Source-derived constraints

- Original SQL schema has 11 tables and manually keyed integer IDs (not `IDENTITY`). `01_AdditiveSetup.sql` adds sequences/default constraints starting above current maximum IDs.
- The original `sales` table lacks payment method/status and cashier fields; `01_AdditiveSetup.sql` adds them.
- The supplied full SQL file includes a `TESTING ONLY` section with destructive `DELETE` statements. Do not execute the entire file against a populated database.
- StockVision has a separate SQLite catalog. This package does not synchronize products from SQL Server to Python.
- StockVision detections remain suggestions; no AI output changes stock or shelf quantity. Alerts are based on a staff-recorded shelf quantity only.

## Handoff work completed (2026-12-11)

- Added category CRUD and atomic product + initial inventory creation.
- Corrected image MIME type sent to StockVision based on validated JPG/PNG/WEBP extension.
- Added Identity integration, first-owner registration, four roles, and role-protected MVC access.
- Added suppliers, basic purchase orders, returns/refunds, audit log, product/category thresholds and alert acknowledgement.
- Added shelf detection persistence and staff review workflow without automatic stock changes.
- Added analytics queries and an English/Arabic culture/RTL shell toggle.
- Build/runtime tests were not executed because .NET SDK and target SQL Server were unavailable in this environment.
