
IF OBJECT_ID(N'dbo.CK_products_date', N'C') IS NOT NULL
    ALTER TABLE dbo.products DROP CONSTRAINT CK_products_date;

IF EXISTS (
    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = 'products'
      AND COLUMN_NAME = 'production_date' AND IS_NULLABLE = 'NO'
)
    ALTER TABLE dbo.products ALTER COLUMN production_date DATE NULL;

IF EXISTS (
    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = 'products'
      AND COLUMN_NAME = 'expiration_date' AND IS_NULLABLE = 'NO'
)
    ALTER TABLE dbo.products ALTER COLUMN expiration_date DATE NULL;
