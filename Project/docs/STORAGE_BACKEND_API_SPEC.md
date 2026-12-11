# Storage Management Backend REST API Specification

This document defines the REST API endpoints for the **Storage** workspace (`src/routes/index.tsx` — `StorageApp`), compatible with the `Market_El3omda_w_4orakaoh` SQL Server database schema (`MarketEl3omdaW4orakaoh.sql`).

> **Important Database Notes**
> - All existing tables in `Market_El3omda_w_4orakaoh` use **manual integer primary keys without `IDENTITY`** (`ISNULL(MAX(id), 0) + 1` inside a transaction using `WITH (UPDLOCK, HOLDLOCK)`).
> - Never allow `inventory.quantity_in_stock` to become negative (`CK_inventory_qty`: `quantity_in_stock >= 0`).
> - Always enforce `expiration_date > production_date` (`CK_products_date`) and `price >= 0` (`CK_products_price`).
> - Do not duplicate existing tables (`categories`, `products`, `inventory`, `stock_movements`, `sales`, `sale_items`, `alerts`, `restocking_tasks`).

---

## 1. Dashboard Overview

### `GET /api/storage/dashboard`

Returns summary counts, recently added products, and recent unresolved alerts.

**Success Response (`200 OK`)**
```json
{
  "metrics": {
    "total_products": 6,
    "total_stock": 120,
    "low_stock_count": 1,
    "out_of_stock_count": 1
  },
  "recent_products": [
    {
      "id": 1,
      "sku": "BC-CHS",
      "barcode": "6221000000011",
      "name": "Big Chips - Cheese",
      "brand": "Big Chips",
      "category_name": "Snacks",
      "price": 10.0,
      "is_active": true
    }
  ],
  "recent_alerts": [
    {
      "id": 1001,
      "product_id": 4,
      "product_name": "Molto Twist",
      "alert_type": "OUT_OF_STOCK",
      "severity": "CRITICAL",
      "message": "Stock for Molto Twist is 0 (min 10)",
      "quantity_on_shelf": 0,
      "quantity_in_stock": 0,
      "min_stock_level": 10
    }
  ]
}
```

---

## 2. Products (`products` & `categories`)

### `GET /api/products?search={query}`

List products (optionally filtered by `name`, `barcode`, or `sku`). Joins `categories` for `category_name` and `inventory` for `quantity_in_stock`.

**Success Response (`200 OK`)**
```json
[
  {
    "id": 1,
    "name": "Big Chips - Cheese",
    "brand": "Big Chips",
    "sku": "BC-CHS",
    "barcode": "6221000000011",
    "price": 10.0,
    "purchase_price": 7.0,
    "category_id": 1,
    "category_name": "Snacks",
    "min_stock_level": 10,
    "shelf_location": "A1",
    "is_active": true,
    "production_date": "2026-11-19",
    "expiration_date": "2027-11-19",
    "quantity_in_stock": 50
  }
]
```

### `POST /api/products`

Create a new product and initialize its `inventory` row (`quantity_in_stock = 0`) inside **one SQL transaction**.

**Request Body**
```json
{
  "name": "Molto Twist",
  "brand": "Edita",
  "sku": "MT-001",
  "barcode": "0062210000000",
  "category_id": 1,
  "price": 25.0,
  "purchase_price": 19.0,
  "min_stock_level": 10,
  "shelf_location": "A2",
  "production_date": "2026-11-19",
  "expiration_date": "2027-08-19",
  "is_active": true
}
```

**Backend Validation & Rules**
1. Validate `expiration_date > production_date` and `price >= 0`.
2. Ensure `barcode` and `sku` (when provided) are unique (`UX_products_barcode`, `UX_products_sku`).
3. Generate `products.id` and `inventory.id` manually (`MAX(id) + 1`).
4. Insert into `products` and insert initial row into `inventory` (`quantity_in_stock = 0`).

**Success Response (`201 Created`)**
Returns the created product object.

### `PUT /api/products/{id}`

Update an existing product's details (`name`, `brand`, `sku`, `barcode`, `category_id`, `price`, `purchase_price`, `min_stock_level`, `shelf_location`, `production_date`, `expiration_date`, `is_active`).

**Success Response (`200 OK`)**
Returns the updated product object.

### `DELETE /api/products/{id}`

Deactivate or delete a product.
- **Recommended database-safe behavior**: Because `sale_items`, `stock_movements`, `alerts`, and `restocking_tasks` have foreign keys to `products(id)`, set `is_active = 0` (soft delete) if the product has existing history, or delete the `inventory` and `products` rows inside one transaction if no history exists.

**Success Response (`200 OK`)**
```json
{ "message": "Product deleted or deactivated.", "id": 4 }
```

---

## 3. Inventory & Stock History (`inventory` & `stock_movements`)

### `GET /api/inventory`

List current stock levels for all products (`products` JOIN `inventory`).

**Success Response (`200 OK`)**
```json
[
  {
    "inventory_id": 1,
    "product_id": 1,
    "name": "Big Chips - Cheese",
    "barcode": "6221000000011",
    "quantity_in_stock": 50,
    "quantity_on_shelf": 30,
    "min_stock_level": 10,
    "updated_at": "2026-12-11T18:00:00.000Z"
  }
]
```

### `POST /api/inventory/{productId}/adjust`

Update `inventory.quantity_in_stock` and record a matching entry in `stock_movements` inside **one SQL transaction**.

**Request Body**
```json
{
  "new_quantity": 60,
  "movement_type": "RECEIVE",
  "reason": "Restocked from supplier delivery",
  "reference": "PO-1004",
  "employee": "Ahmed"
}
```

**Backend Validation & Transaction Rules**
1. Require non-empty `reason` and `new_quantity >= 0` (`CK_inventory_qty`).
2. Calculate `delta = new_quantity - current_quantity_in_stock`.
3. Reject if `delta === 0` (`CK_stock_movements_qty` requires `quantity <> 0`).
4. Validate `movement_type` is one of `'RECEIVE'`, `'DELIVERY'`, `'SALE'`, `'WASTE'`, `'ADJUSTMENT'`, `'RETURN'` (`CK_stock_movements_type`).
5. Update `inventory SET quantity_in_stock = @new_quantity, updated_at = SYSDATETIME()`.
6. Insert into `stock_movements (id, product_id, movement_type, quantity, reason, reference, employee, created_at)` with `quantity = @delta`.
7. Commit together; roll back on any failure.

**Success Response (`200 OK`)**
Returns updated inventory item and created `stock_movements` record.

### `GET /api/stock-movements?limit=50`

Retrieve recent stock movement history (`stock_movements` JOIN `products`).

**Success Response (`200 OK`)**
```json
[
  {
    "id": 7,
    "product_id": 3,
    "product_name": "V-Cola - كولا",
    "movement_type": "SALE",
    "quantity": -1,
    "reason": null,
    "reference": "SALE-1",
    "employee": "Cashier 1",
    "created_at": "2026-12-11T17:45:00.000Z"
  }
]
```

---

## 4. Alerts (`alerts`)

### `GET /api/alerts?resolved=false`

List low-stock, out-of-stock, and shelf alerts (`alerts` LEFT JOIN `products` LEFT JOIN `inventory`).

**Success Response (`200 OK`)**
```json
[
  {
    "id": 1001,
    "product_id": 4,
    "product_name": "Molto Twist",
    "alert_type": "OUT_OF_STOCK",
    "severity": "CRITICAL",
    "message": "Stock for Molto Twist is 0 (min 10)",
    "is_resolved": false,
    "quantity_on_shelf": 0,
    "quantity_in_stock": 0,
    "min_stock_level": 10,
    "created_at": "2026-12-11T16:00:00.000Z"
  }
]
```

### `PATCH /api/alerts/{id}/resolve`

Mark an alert as resolved (`is_resolved = 1`, `resolved_at = SYSDATETIME()`).

**Success Response (`200 OK`)**
```json
{ "id": 1001, "is_resolved": true, "resolved_at": "2026-12-11T18:45:00.000Z" }
```

---

## 5. Returns (`stock_movements`)

### `GET /api/returns`

List customer return entries (`stock_movements` WHERE `movement_type = 'RETURN'`).

### `POST /api/returns`

Record a customer return and optionally restore `inventory.quantity_in_stock` inside **one SQL transaction**.

**Request Body**
```json
{
  "product_id": 1,
  "quantity": 2,
  "reason": "Damaged packaging",
  "refund_amount": 20.0,
  "restore_stock": true,
  "employee": "Staff 1"
}
```

**Backend Validation & Transaction Rules**
1. Validate `quantity > 0` and non-empty `reason`.
2. If `restore_stock` is `true`, execute inside one SQL transaction:
   - `UPDATE inventory SET quantity_in_stock = quantity_in_stock + @quantity, updated_at = SYSDATETIME() WHERE product_id = @product_id`.
   - Insert into `stock_movements` with `movement_type = 'RETURN'`, `quantity = @quantity`, `reason = @reason`, `unit_cost = @refund_amount` (or store refund in a return reference/notes).
3. Commit on success; roll back on failure.

> **Schema Note:** `MarketEl3omdaW4orakaoh.sql` does not have a separate `returns` table. Stock-restoring returns are tracked in `stock_movements` (`movement_type = 'RETURN'`). If non-stock-restoring refunds must also be persisted, add a minimal `customer_returns` table in a separate migration.

**Success Response (`201 Created`)**
```json
{
  "id": 8,
  "product_id": 1,
  "product_name": "Big Chips - Cheese",
  "quantity": 2,
  "reason": "Damaged packaging",
  "refund_amount": 20.0,
  "restore_stock": true,
  "created_at": "2026-12-11T18:50:00.000Z"
}
```

---

## 6. Reports (`products`, `inventory`, `sale_items`, `stock_movements`)

### `GET /api/reports/overview`

Returns aggregated storage and sales reports computed from existing SQL Server tables.

**Success Response (`200 OK`)**
```json
{
  "stock_levels": [
    {
      "product_id": 3,
      "name": "V-Cola - كولا",
      "quantity_in_stock": 8,
      "min_stock_level": 10,
      "status": "LOW_STOCK"
    }
  ],
  "low_stock": [
    { "product_id": 3, "name": "V-Cola - كولا", "quantity_in_stock": 8 }
  ],
  "out_of_stock": [
    { "product_id": 4, "name": "Molto Twist", "quantity_in_stock": 0 }
  ],
  "top_sellers": [
    { "product_id": 1, "name": "Big Chips - Cheese", "units_sold": 2, "revenue": 20.0 }
  ],
  "slow_movers": [
    { "product_id": 5, "name": "Twinkies - Double Cream", "units_sold": 0, "revenue": 0.0 }
  ],
  "expiring_soon": [
    {
      "product_id": 6,
      "name": "Fresh Milk 1L",
      "expiration_date": "2026-12-01",
      "days_left": -10
    }
  ]
}
```

---

## 7. Suppliers (Schema Extension Required)

The existing `StorageApp` UI (`SuppliersSection`) includes supplier CRUD (`id`, `name`, `phone`, `email`, `address`), while `MarketEl3omdaW4orakaoh.sql` currently only stores `products.brand` as text and does **not** have a `suppliers` table yet.

If backend persistence is needed for the Suppliers tab, add a `suppliers` table first, then implement:

- `GET /api/suppliers` — List all suppliers
- `POST /api/suppliers` — Create a supplier (`{ "name", "phone", "email", "address" }`)
- `PUT /api/suppliers/{id}` — Update a supplier
- `DELETE /api/suppliers/{id}` — Delete a supplier

**Sample Payload (`200 OK` / `201 Created`)**
```json
{
  "id": 201,
  "name": "Edita",
  "phone": "(555) 013-2401",
  "email": "orders@edita.example",
  "address": "14 Market Road"
}
```
