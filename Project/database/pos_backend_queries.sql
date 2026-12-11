-- Reference SQL Server queries and atomic transaction template for the POS Backend
-- Compatible with Market_El3omda_w_4orakaoh schema (manual integer primary keys, no IDENTITY).

USE Market_El3omda_w_4orakaoh;
GO

-- ============================================================================
-- 1. GET /api/products/barcode/{barcode}
-- Retrieve product details and current stock quantity by barcode.
-- Backend checks:
--   - Return 404 if no row found
--   - Return product with is_active and quantity_in_stock so POS can show
--     specific messages for inactive or out-of-stock products.
-- ============================================================================
/*
SELECT
    p.id,
    p.name,
    p.barcode,
    p.sku,
    p.price,
    p.brand,
    p.category_id,
    p.image_path,
    p.is_active,
    ISNULL(i.quantity_in_stock, 0) AS quantity_in_stock,
    i.quantity_on_shelf
FROM products p
LEFT JOIN inventory i ON i.product_id = p.id
WHERE p.barcode = @barcode;
*/

-- ============================================================================
-- 2. POST /api/sales
-- Complete a POS sale inside ONE atomic SQL Server transaction.
-- Request input: payment_method ('CASH' or 'CARD'), items [{ product_id, quantity }], cashier_name
-- Notes:
--   - All primary keys (sales.id, sale_items.id, stock_movements.id) are generated
--     manually using MAX(id) + 1 with UPDLOCK, HOLDLOCK inside the transaction.
--   - Prices are always read from products.price (never trusted from the client).
--   - Inventory is guarded with quantity_in_stock >= @qty so stock never goes negative.
-- ============================================================================
/*
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRAN;

    IF @payment_method NOT IN ('CASH', 'CARD')
        THROW 50002, 'Invalid payment method. Allowed values are CASH or CARD.', 1;

    -- Generate next sales.id safely inside the transaction
    DECLARE @saleId INT;
    SELECT @saleId = ISNULL(MAX(id), 0) + 1
    FROM sales WITH (UPDLOCK, HOLDLOCK);

    -- Calculate total_amount using DB prices (after validating every item is active & in stock)
    DECLARE @totalAmount FLOAT = 0;

    -- Example loop / set-based validation over @items table-valued parameter or JSON:
    -- 1. Verify product exists and is_active = 1
    -- 2. Verify inventory.quantity_in_stock >= item.quantity
    -- 3. Sum item.quantity * products.price into @totalAmount

    INSERT INTO sales (id, sale_date, total_amount, source, payment_method, notes, created_at)
    VALUES (@saleId, SYSDATETIME(), @totalAmount, 'POS', @payment_method, @notes, SYSDATETIME());

    DECLARE @nextSaleItemId INT;
    SELECT @nextSaleItemId = ISNULL(MAX(id), 0) + 1
    FROM sale_items WITH (UPDLOCK, HOLDLOCK);

    DECLARE @nextMovementId INT;
    SELECT @nextMovementId = ISNULL(MAX(id), 0) + 1
    FROM stock_movements WITH (UPDLOCK, HOLDLOCK);

    -- For each purchased item (@productId, @qty):
    --   a) Read @unitPrice = price FROM products WHERE id = @productId AND is_active = 1
    --      IF @@ROWCOUNT = 0 THROW 50003, 'Product does not exist or is inactive.', 1;
    --   b) SET @subtotal = @qty * @unitPrice;
    --   c) INSERT INTO sale_items (id, sale_id, product_id, quantity, unit_price, subtotal)
    --      VALUES (@nextSaleItemId, @saleId, @productId, @qty, @unitPrice, @subtotal);
    --   d) UPDATE inventory
    --      SET quantity_in_stock = quantity_in_stock - @qty,
    --          updated_at = SYSDATETIME()
    --      WHERE product_id = @productId AND quantity_in_stock >= @qty;
    --      IF @@ROWCOUNT = 0 THROW 50001, 'Insufficient stock for product.', 1;
    --   e) INSERT INTO stock_movements
    --      (id, product_id, movement_type, quantity, reason, reference, employee, created_at)
    --      VALUES
    --      (@nextMovementId, @productId, 'SALE', -@qty, N'POS Cashier Sale', CONCAT('SALE-', @saleId), @cashierName, SYSDATETIME());

    COMMIT;

    -- Return @saleId to caller
    SELECT @saleId AS id;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK;
    THROW;
END CATCH;
*/

-- ============================================================================
-- 3. GET /api/sales/{id}
-- Retrieve completed sale header and items for receipt generation.
-- ============================================================================
/*
SELECT
    s.id,
    s.sale_date,
    s.total_amount,
    s.source,
    s.payment_method,
    s.notes,
    s.created_at
FROM sales s
WHERE s.id = @saleId;

SELECT
    si.id,
    si.sale_id,
    si.product_id,
    p.name AS product_name,
    p.barcode,
    si.quantity,
    si.unit_price,
    si.subtotal
FROM sale_items si
JOIN products p ON p.id = si.product_id
WHERE si.sale_id = @saleId
ORDER BY si.id;
*/
