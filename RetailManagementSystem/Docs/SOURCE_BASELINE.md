# Source baseline — 2026-12-11

## Supplied sources inspected
- `RetailManagementSystem_Starter.zip`
- `MarketEl3omdaW4orakaoh(3).sql`
- `DOC-20261111-WA0026.xlsx`
- StockVision-AI public repository README

## Workbook counts
- 20 Functional Requirements (FR_01–FR_07 and FR_11–FR_23; numbering has gaps).
- 15 Non-Functional Requirements (NFR_01, NFR_02, NFR_04–NFR_16; numbering has gaps).

## Database facts
The supplied SQL defines 11 tables:
`categories`, `products`, `inventory`, `stock_movements`, `sales`, `sale_items`,
`alerts`, `restocking_tasks`, `shelf_observations`, `detections`, and `ai_conversations`.

The supplied SQL's original `sales` table does not define `payment_method`,
`payment_status`, or `cashier_name`. The project's additive patch adds these
columns. The SQL file also contains a TESTING ONLY section that deletes rows
from business tables and inserts sample records. Do not execute the full
uploaded SQL file against a populated database.

All original primary keys are plain integer keys, not IDENTITY columns.
The project's additive patch creates SQL Sequences and DEFAULT constraints
to generate new IDs without replacing existing IDs.

## Source limitations
StockVision's README states that the current vision workflow returns detected
objects and bounding boxes, but does not infer empty shelves, shelf gaps,
occupancy, or stock status. Its vision output must remain advisory and must not
write inventory quantities.

## Current implementation changes in this work session
1. Added Categories MVC CRUD (list, create, edit, safe delete).
2. Category deletion is blocked while products are assigned to it.
3. Product creation now saves the product and its initial inventory row in one
   SQL transaction.
4. Shelf image upload now sends the matching MIME type for JPG/JPEG, PNG, and
   WEBP instead of always declaring JPEG.

## Verification status
- Source inspection: completed for the supplied files.
- .NET build: not run; the current execution environment does not have the
  .NET SDK installed.
- SQL execution: not run.
- Runtime/integration tests: not run.
