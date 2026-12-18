/*
   Reset the MVC app's configured database to a first-use state.
   Clears application records and accounts. Keeps Identity roles, the schema,
   migration metadata, and exactly one active Main Branch for app startup.
   Run only against Market_El3omda_w_4orakaoh_2 after stopping the MVC app.
*/
IF DB_NAME() <> N'Market_El3omda_w_4orakaoh_2'
    THROW 51000, 'Wrong database. Connect to Market_El3omda_w_4orakaoh_2 before running this reset.', 1;

SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @tables TABLE
(
    schema_name sysname NOT NULL,
    table_name sysname NOT NULL,
    PRIMARY KEY (schema_name, table_name)
);

INSERT INTO @tables (schema_name, table_name)
SELECT s.name, t.name
FROM sys.tables t
JOIN sys.schemas s ON s.schema_id = t.schema_id
WHERE t.is_ms_shipped = 0
  AND NOT (s.name = N'dbo' AND t.name IN (N'AspNetRoles', N'branches', N'__EFMigrationsHistory'));

DECLARE @schema sysname;
DECLARE @table sysname;
DECLARE @qualified nvarchar(517);
DECLARE @sql nvarchar(max);

DECLARE table_cursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT schema_name, table_name FROM @tables ORDER BY schema_name, table_name;
OPEN table_cursor;
FETCH NEXT FROM table_cursor INTO @schema, @table;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @qualified = QUOTENAME(@schema) + N'.' + QUOTENAME(@table);
    SET @sql = N'ALTER TABLE ' + @qualified + N' NOCHECK CONSTRAINT ALL;';
    EXEC sys.sp_executesql @sql;
    FETCH NEXT FROM table_cursor INTO @schema, @table;
END;
CLOSE table_cursor;
DEALLOCATE table_cursor;

DECLARE delete_cursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT schema_name, table_name FROM @tables ORDER BY schema_name, table_name;
OPEN delete_cursor;
FETCH NEXT FROM delete_cursor INTO @schema, @table;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @qualified = QUOTENAME(@schema) + N'.' + QUOTENAME(@table);
    SET @sql = N'DELETE FROM ' + @qualified + N';';
    EXEC sys.sp_executesql @sql;
    FETCH NEXT FROM delete_cursor INTO @schema, @table;
END;
CLOSE delete_cursor;
DEALLOCATE delete_cursor;

IF OBJECT_ID(N'dbo.branches', N'U') IS NOT NULL
BEGIN
    DECLARE @mainBranchId int;
    SELECT TOP (1) @mainBranchId = id
    FROM dbo.branches
    ORDER BY CASE WHEN is_main_store = 1 THEN 0 ELSE 1 END, id;

    IF @mainBranchId IS NULL
    BEGIN
        INSERT INTO dbo.branches (name, is_active, is_main_store, created_at)
        VALUES (N'Main Branch', 1, 1, SYSDATETIME());
        SET @mainBranchId = CONVERT(int, SCOPE_IDENTITY());
    END;

    UPDATE dbo.branches
    SET is_active = CASE WHEN id = @mainBranchId THEN 1 ELSE is_active END,
        is_main_store = CASE WHEN id = @mainBranchId THEN 1 ELSE 0 END;

    DELETE FROM dbo.branches WHERE id <> @mainBranchId;
END;

/* Reset identity values only for tables that have just been emptied. */
DECLARE identity_cursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT s.name, t.name
    FROM sys.identity_columns ic
    JOIN sys.tables t ON t.object_id = ic.object_id
    JOIN sys.schemas s ON s.schema_id = t.schema_id
    JOIN @tables x ON x.schema_name = s.name AND x.table_name = t.name;
OPEN identity_cursor;
FETCH NEXT FROM identity_cursor INTO @schema, @table;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @qualified = QUOTENAME(@schema) + N'.' + QUOTENAME(@table);
    SET @sql = N'DBCC CHECKIDENT (''' + REPLACE(@schema + N'.' + @table, N'''', N'''''') + N''', RESEED, 0) WITH NO_INFOMSGS;';
    EXEC sys.sp_executesql @sql;
    FETCH NEXT FROM identity_cursor INTO @schema, @table;
END;
CLOSE identity_cursor;
DEALLOCATE identity_cursor;

/* The MVC app's older tables use sequences instead of IDENTITY. */
DECLARE sequence_cursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT s.name, seq.name
    FROM sys.sequences seq
    JOIN sys.schemas s ON s.schema_id = seq.schema_id
    WHERE s.name = N'dbo'
      AND seq.name IN
      (N'seq_categories_id', N'seq_products_id', N'seq_inventory_id', N'seq_stock_movements_id',
       N'seq_sales_id', N'seq_sale_items_id', N'seq_alerts_id', N'seq_restocking_tasks_id',
       N'seq_shelf_observations_id', N'seq_detections_id', N'seq_ai_conversations_id');
OPEN sequence_cursor;
FETCH NEXT FROM sequence_cursor INTO @schema, @table;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'ALTER SEQUENCE ' + QUOTENAME(@schema) + N'.' + QUOTENAME(@table) + N' RESTART WITH 1;';
    EXEC sys.sp_executesql @sql;
    FETCH NEXT FROM sequence_cursor INTO @schema, @table;
END;
CLOSE sequence_cursor;
DEALLOCATE sequence_cursor;

/* Revalidate every constraint so the reset cannot leave untrusted foreign keys. */
DECLARE constraint_cursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT schema_name, table_name FROM @tables
    UNION ALL
    SELECT N'dbo', N'branches' WHERE OBJECT_ID(N'dbo.branches', N'U') IS NOT NULL;
OPEN constraint_cursor;
FETCH NEXT FROM constraint_cursor INTO @schema, @table;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @qualified = QUOTENAME(@schema) + N'.' + QUOTENAME(@table);
    SET @sql = N'ALTER TABLE ' + @qualified + N' WITH CHECK CHECK CONSTRAINT ALL;';
    EXEC sys.sp_executesql @sql;
    FETCH NEXT FROM constraint_cursor INTO @schema, @table;
END;
CLOSE constraint_cursor;
DEALLOCATE constraint_cursor;

COMMIT TRANSACTION;
PRINT 'MVC database reset complete. Roles and one active Main Branch were retained; all application data and accounts were cleared.';
