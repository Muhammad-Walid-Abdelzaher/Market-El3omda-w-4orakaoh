# Retail Management System — Final source package

ASP.NET Core MVC / C# / .NET 10 / EF Core / SQL Server. The Python StockVision-AI service remains external and is called through `HttpClient`; its source code is not included or modified.

> This is a completed source-code handoff for the supplied starter project and workbook, but it is **not certified production-ready**. The environment used to prepare this package does not contain the .NET SDK or access to your SQL Server, so compilation, integration tests, payment-provider tests, and deployment tests could not be executed here. The requirements matrix identifies remaining work and verification explicitly.

## Implemented in this package

- Product list/search/create/edit/deactivate; categories CRUD with deletion blocked when products reference a category.
- SQL Server inventory, receiving, stock movement history and atomic POS checkout.
- Barcode lookup endpoint used by the MVC POS page; cart quantity editing/removal and printable receipt.
- Cash/card tender recording. This is a local payment-method record, **not** a bank/card gateway integration.
- Stock alerts generated from recorded `quantity_on_shelf`, product/category thresholds, acknowledgement and resolution. An alert check is user-triggered; it is not a live camera scheduler.
- Supplier directory and purchase orders (one product line per order in this first workflow), receive/cancel statuses and stock receiving.
- Returns linked to the original sale, over-return prevention, refund records and optional stock restoration.
- ASP.NET Core Identity with hashed passwords, first-owner registration, roles (`Owner`, `Manager`, `Cashier`, `StockStaff`), and role-protected MVC controllers/actions.
- Audit log for key product, category, inventory, POS, alert, purchase-order, return and AI-review actions.
- Sales/inventory CSV exports and analytics queries for top sellers, slow movers and daily sales totals.
- StockVision image upload with validated image MIME type; analysis JSON and individual detections are saved for employee review. Reviewing detections does not update inventory.
- English/Arabic culture cookie and RTL document direction. Most labels/content are still English; full Arabic translation is not complete.

## Workbook coverage

See `Docs/REQUIREMENTS_STATUS.md` for every supplied FR/NFR and its implementation status. The workbook includes FR_01–FR_07 and FR_11–FR_23 (FR_08–FR_10 are not present in the workbook), plus NFR_01, NFR_02 and NFR_04–NFR_16.

## Database setup — read before running SQL

The primary database is `Market_El3omda_w_4orakaoh` and SQL Server remains the source of truth.

1. Take a full SQL Server backup.
2. If creating a brand-new empty database, run `Database/00_OriginalSchema_Reference.sql` to create the original 11-table schema. If your database already exists, **do not run the schema reference script**.
3. Run `Database/01_AdditiveSetup.sql`. It adds SQL Sequences/default constraints for the original manually-keyed integer IDs (starting above each table's current maximum) and adds the payment metadata columns to `sales`.
4. Run `Database/02_FeaturesAndIdentity.sql`. It adds suppliers, purchase orders, returns, audit logs, thresholds, acknowledgement fields, and ASP.NET Core Identity tables. It does not delete existing business rows.
5. Review the target database name in each script before execution. Test scripts against a backup copy first.

**Never run the entire user-supplied `MarketEl3omdaW4orakaoh(3).sql` against a populated database.** Its `TESTING ONLY` section contains DELETE statements for alerts, sale items, sales, stock movements, inventory, products and categories. That section is destructive. A schema-only reference copy is included as `00_OriginalSchema_Reference.sql`.

The app deliberately does not call `EnsureCreated`, `EnsureDeleted`, or automatically run EF migrations. Existing IDs and rows must be preserved. Original tables use sequences/default constraints rather than assuming `IDENTITY`; the new additive tables use identity keys.

## Configuration and run

Requirements: .NET 10 SDK and SQL Server access.

The included `appsettings.json` uses Windows LocalDB for local development. Update `ConnectionStrings:RetailDatabase` for your SQL Server instance. Keep credentials in User Secrets or environment variables for non-local deployments. Set `StockVision:BaseUrl` to the Python service URL.

```powershell
cd RetailManagementSystem
dotnet restore
dotnet build
dotnet run
```

On first launch, open `/Account/Login` and choose **Create first owner account**. Registration is available only while the Identity user table is empty. The first user receives the `Owner` role. The application creates the four role names on startup after the Identity schema exists.

The Python service must be started separately. The MVC application calls:
- `POST /api/vision/analyze` with multipart `file`, optional `shelf_location`, and `confidence`.
- `GET /api/vision/analyses` is available in the client wrapper for later history synchronization.

## Important boundaries and known limitations

- Python's separate SQLite catalog is not the master product or inventory database. Product synchronization is not implemented in this package.
- The MVC app does not call Python's sales endpoint.
- AI detections are suggestions. The application stores and exposes detections for staff review, but does not automatically adjust stock, shelf counts, or restocking tasks based on AI output.
- Low/out-of-shelf alerts use a staff-recorded `quantity_on_shelf`; they are not inferred from AI detections. If shelf quantity is unknown (`NULL`), the alert checker skips that product.
- POS records cash/card selection as completed after cashier confirmation. No card acquirer, payment terminal, settlement, or payment-failure callback is integrated.
- Purchase orders currently support one product line per order in the basic create screen.
- CSV exports open in Excel, but native `.xlsx` and PDF exports are not included.
- Sales analytics show daily totals in a table; interactive charts and week/month grouping are not included.
- Audit logging covers key workflows, not every possible read or mutation. Audit retention/immutability controls are not configured.
- The language selector changes culture and RTL direction, but full Arabic resource translations are still required.
- No automatic daily backup scheduler, restore drill, high-availability setup, or 99.5% uptime evidence is included.
- Egyptian tax/e-invoice compliance must be checked against current official requirements by the business/accountant before production use. The receipt is a basic operational receipt, not a certified tax invoice.
- The upload form requires the operator to confirm a shelf-only image. This is not automated face detection or blurring. Do not upload customer-facing camera footage until privacy-safe preprocessing and the Python storage behavior have been reviewed.
- NFR timing, availability, scanner hardware, multi-branch, Linux deployment, and load targets require real environment testing.

## Security / deployment checklist

- Install the additive Identity schema before starting the application.
- Create the first Owner account immediately and then disable public registration (it is already blocked after the first user exists).
- Configure a trusted HTTPS certificate and SQL Server TLS for deployment.
- Store connection credentials outside source control.
- Restrict network access to the Python service; do not expose it publicly without authentication.
- Configure SQL Server backups and test restoration.
- Review role access and audit retention before production.

## Test plan

See `Docs/TEST_PLAN.md`. Build and database tests must be run on a machine with the .NET 10 SDK and a disposable SQL Server database before deploying this package.
