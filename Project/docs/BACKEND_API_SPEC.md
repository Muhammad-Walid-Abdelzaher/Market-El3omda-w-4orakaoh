# POS Backend REST API Specification

This document defines the REST API endpoints expected by the Cashier / POS frontend (`src/api/posApi.js`).

## Database Prerequisite

Run `database/migration_add_payment_method.sql` on `Market_El3omda_w_4orakaoh` to add `payment_method VARCHAR(10)` (`CHECK (payment_method IN ('CASH', 'CARD'))`) to the `sales` table.

See `database/pos_backend_queries.sql` for the SQL Server queries and single-transaction pattern (including manual integer primary-key generation without `IDENTITY`).

---

## Endpoints

### 1. `GET /api/products/barcode/{barcode}`

Look up a product and its available stock quantity by barcode.

**Success Response (`200 OK`)**
```json
{
  "id": 1,
  "name": "Big Chips - Cheese",
  "barcode": "6221000000011",
  "sku": "BC-CHS",
  "price": 10.0,
  "brand": "Big Chips",
  "category_id": 1,
  "image_path": null,
  "is_active": true,
  "quantity_in_stock": 48
}
```

**Error Responses**
- `404 Not Found`: `{ "message": "Product not found for this barcode." }`
- `500 Internal Server Error`: `{ "message": "Database error while looking up product." }`

---

### 2. `POST /api/sales`

Create a POS sale, insert `sale_items`, deduct `inventory.quantity_in_stock`, and insert `stock_movements` (`movement_type = 'SALE'`, negative `quantity`, `reference = 'SALE-{id}'`) inside **one SQL transaction**.

**Request Body**
```json
{
  "source": "POS",
  "payment_method": "CASH",
  "cash_received": 50.0,
  "cashier_name": "Cashier 1",
  "items": [
    { "product_id": 1, "quantity": 2 },
    { "product_id": 3, "quantity": 1 }
  ]
}
```

**Backend Validation & Transaction Rules**
1. Reject empty `items` or invalid `payment_method` (`'CASH'` or `'CARD'` only).
2. Re-read each product's `price`, `is_active`, and `inventory.quantity_in_stock` from SQL Server inside the transaction.
3. Reject inactive products (`is_active = 0`) and insufficient stock (`quantity_in_stock < quantity`).
4. Calculate `subtotal = quantity * products.price` and `total_amount = SUM(subtotal)` on the backend.
5. Insert into `sales` with `source = 'POS'` and `payment_method`.
6. Insert into `sale_items`.
7. Deduct `inventory.quantity_in_stock` with `WHERE product_id = @id AND quantity_in_stock >= @qty`.
8. Insert `stock_movements` with `movement_type = 'SALE'`, `quantity = -@qty`, `reference = 'SALE-' + @saleId`.
9. Commit on success; rollback everything on any error.

**Success Response (`201 Created`)**
```json
{
  "id": 2,
  "sale_date": "2026-12-11T18:30:00.000Z",
  "total_amount": 34.5,
  "source": "POS",
  "payment_method": "CASH"
}
```

**Error Responses**
- `400 Bad Request`: Invalid cart or payment method
- `409 Conflict`: Insufficient stock or inactive product
- `500 Internal Server Error`: Transaction failed and rolled back

---

### 3. `GET /api/sales/{id}`

Fetch a committed sale and all its line items to render the receipt.

**Success Response (`200 OK`)**
```json
{
  "id": 2,
  "sale_date": "2026-12-11T18:30:00.000Z",
  "total_amount": 34.5,
  "source": "POS",
  "payment_method": "CASH",
  "items": [
    {
      "id": 3,
      "product_id": 1,
      "product_name": "Big Chips - Cheese",
      "barcode": "6221000000011",
      "quantity": 2,
      "unit_price": 10.0,
      "subtotal": 20.0
    },
    {
      "id": 4,
      "product_id": 3,
      "product_name": "V-Cola - كولا",
      "barcode": "6221000000014",
      "quantity": 1,
      "unit_price": 14.5,
      "subtotal": 14.5
    }
  ]
}
```

---

## Switching from Mock Mode to the Real Backend

In `src/api/posApi.js`, set `USE_MOCK_DATA` to `false` (or set `VITE_USE_MOCK_API=false` in a `.env` file) once the backend server is running and proxied/hosted at `/api`.
