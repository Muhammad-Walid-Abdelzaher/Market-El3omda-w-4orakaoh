# Local build and acceptance test plan

## A. Safe database preparation

1. Back up `Market_El3omda_w_4orakaoh`.
2. Use a disposable restored copy for the first test run.
3. Confirm the database name in each SQL script.
4. If creating a fresh empty database, run `Database/00_OriginalSchema_Reference.sql` only. For an existing database, do not run it.
5. Run `Database/01_AdditiveSetup.sql`, then `Database/02_FeaturesAndIdentity.sql`.
6. Verify the original row counts and IDs did not change. Verify sequences/default constraints exist for the 11 original tables and the new Identity/feature tables exist.
7. Never execute the TESTING ONLY DELETE/seed block from the supplied full SQL file on a populated database.

## B. Build and startup

```powershell
dotnet restore
dotnet build
dotnet run
```

- Confirm no compilation errors or EF model mapping errors.
- Confirm the app connects to the intended SQL Server database.
- Open `/Account/Login`; with no users, use the first-owner registration link.
- Create an Owner account; confirm a second public registration attempt returns 404.
- Create Manager, Cashier and StockStaff test accounts from Users.
- Verify each role can access only its permitted controllers/actions.

## C. Product and category

- Create/edit category; verify duplicate category name is rejected.
- Attempt category deletion while products reference it; deletion must be blocked.
- Create product; verify both `products` and `inventory` rows are created.
- Try duplicate barcode/SKU and invalid production/expiry dates.
- Deactivate a product; verify historical sale rows remain.
- Verify Cashier cannot create/edit/deactivate products but can use barcode lookup.

## D. Inventory and POS

- Receive stock; verify `inventory.quantity_in_stock` and one `RECEIVE` row in `stock_movements`.
- Try zero/negative receive quantity.
- Scan a known barcode in POS; confirm name/price appear.
- Change cart quantity, remove a line and verify total recalculation.
- Complete a cash sale and a card-recorded sale; verify sale, sale_items, inventory deduction and negative `SALE` movements.
- Force insufficient stock; verify no sale or stock movement persists.
- Run two concurrent checkouts against low stock; verify stock never becomes negative.
- Print receipt; verify cashier, date, lines and total.

## E. Alerts and thresholds

- Configure a product threshold and a category threshold; confirm product threshold wins.
- Set a known `quantity_on_shelf` below threshold; run Check recorded shelf quantities and verify a LOW_SHELF alert.
- Set shelf quantity to zero; verify OUT_OF_SHELF / CRITICAL alert.
- Confirm total stock > 0 recommends restocking from storage; total stock = 0 recommends a purchase order.
- Set shelf quantity NULL; verify the alert checker skips it rather than guessing from total stock or AI.
- Acknowledge and resolve an alert; verify actor/timestamps and audit log entries.

## F. Suppliers, purchase orders and returns

- Create supplier; create a one-line purchase order; receive it and verify inventory + RECEIVE movement.
- Cancel a pending purchase order; verify cancelled orders cannot be received.
- Create a POS sale; return part of a sale item; verify over-return is rejected.
- Test return with stock restoration and without restoration.
- Verify return amount/method and stock movement when restoration is selected.

## G. Identity and audit

- Verify password hashes are stored (never plaintext).
- Verify login lockout after repeated failed attempts.
- Verify unauthenticated requests redirect to login.
- Verify Owner-only user management and Manager/StockStaff/Cashier route restrictions.
- Review audit entries for product price changes, deactivation, inventory receiving, checkout, returns, alert operations and AI review.

## H. StockVision

- Start the Python service separately and verify its `/health` endpoint.
- Upload only a shelf-only image (not customer-facing footage); test JPG, PNG and WEBP MIME types.
- Verify the request is multipart with `file`, optional `shelf_location` and `confidence`.
- Confirm analysis JSON and parsed detections are saved to SQL Server.
- Review/confirm/correct/reject a detection; verify review status and audit log.
- Verify SQL Server inventory and `quantity_on_shelf` do not change after AI analysis or detection review.
- Test unavailable service, timeout, unsupported extension and >15 MB upload.

## I. Reports, localization and deployment

- Check sales date/cashier filters and CSV export in Excel.
- Check inventory report/CSV and analytics queries.
- Switch culture to Arabic; verify `dir=rtl`. Note that resource translations remain incomplete.
- Test print CSS, mobile layout and scanner behavior in the actual store browser.
- Configure HTTPS, SQL Server TLS, secrets, backups, restore drill, monitoring and Python network restrictions before production.
- Obtain accounting/legal review for Egyptian tax invoice compliance and privacy review for image retention/face handling.

## Local test data (created 2026-12-17 while testing online checkout)
- Client test account: `claude.test.client@example.test` / `TestClient2026x` (email verified through OTP).
- Test online order #16: 1 x Pepsi Cola, paid with the simulated Visa test card 4242 4242 4242 4242 (status PAID, delivery PENDING).
- Simulated Visa test cards: 4242 4242 4242 4242 = approved; 4000 0000 0000 0002 = declined; 4000 0000 0000 9995 = insufficient funds.
