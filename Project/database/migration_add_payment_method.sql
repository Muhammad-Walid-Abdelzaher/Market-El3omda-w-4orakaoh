-- Minimal database migration for POS Cashier payment method support
-- Target database: Market_El3omda_w_4orakaoh
-- Adds payment_method VARCHAR(10) allowing only 'CASH' or 'CARD' to the existing sales table.

USE Market_El3omda_w_4orakaoh;
GO

IF COL_LENGTH('dbo.sales', 'payment_method') IS NULL
BEGIN
    ALTER TABLE dbo.sales
    ADD payment_method VARCHAR(10) NULL;
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_sales_payment_method'
      AND parent_object_id = OBJECT_ID(N'dbo.sales')
)
BEGIN
    ALTER TABLE dbo.sales
    ADD CONSTRAINT CK_sales_payment_method
        CHECK (payment_method IN ('CASH', 'CARD'));
END;
GO
