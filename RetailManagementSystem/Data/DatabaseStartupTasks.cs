using Microsoft.EntityFrameworkCore;

namespace RetailManagementSystem.Data;

public static class DatabaseStartupTasks
{
    // Product dates are no longer part of the shared catalog. Expiration stays on receiving batches.
    private const string RemoveProductDatesSql = """
        IF OBJECT_ID(N'dbo.products', N'U') IS NOT NULL
        BEGIN
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;

            DECLARE @columns TABLE (column_name sysname NOT NULL PRIMARY KEY);
            INSERT INTO @columns (column_name) VALUES (N'expiration_date'), (N'production_date');

            DECLARE @columnName sysname;
            DECLARE @columnId int;
            DECLARE @objectId int = OBJECT_ID(N'dbo.products');
            DECLARE @name sysname;
            DECLARE @sql nvarchar(max);

            WHILE EXISTS (SELECT 1 FROM @columns)
            BEGIN
                SELECT TOP (1) @columnName = column_name FROM @columns ORDER BY column_name;
                DELETE FROM @columns WHERE column_name = @columnName;

                IF COL_LENGTH(N'dbo.products', @columnName) IS NOT NULL
                BEGIN
                    SET @columnId = COLUMNPROPERTY(@objectId, @columnName, 'ColumnId');

                    WHILE 1 = 1
                    BEGIN
                        SET @name = NULL;
                        SELECT TOP (1) @name = dc.name
                        FROM sys.default_constraints dc
                        JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
                        WHERE dc.parent_object_id = @objectId AND c.column_id = @columnId;
                        IF @name IS NULL BREAK;
                        SET @sql = N'ALTER TABLE dbo.products DROP CONSTRAINT ' + QUOTENAME(@name);
                        EXEC sys.sp_executesql @sql;
                    END;

                    WHILE 1 = 1
                    BEGIN
                        SET @name = NULL;
                        SELECT TOP (1) @name = cc.name
                        FROM sys.check_constraints cc
                        WHERE cc.parent_object_id = @objectId
                          AND cc.definition LIKE N'%' + @columnName + N'%';
                        IF @name IS NULL BREAK;
                        SET @sql = N'ALTER TABLE dbo.products DROP CONSTRAINT ' + QUOTENAME(@name);
                        EXEC sys.sp_executesql @sql;
                    END;

                    WHILE 1 = 1
                    BEGIN
                        SET @name = NULL;
                        SELECT TOP (1) @name = i.name
                        FROM sys.indexes i
                        JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
                        WHERE i.object_id = @objectId AND ic.column_id = @columnId
                          AND i.is_primary_key = 0 AND i.is_unique_constraint = 0;
                        IF @name IS NULL BREAK;
                        SET @sql = N'DROP INDEX ' + QUOTENAME(@name) + N' ON dbo.products';
                        EXEC sys.sp_executesql @sql;
                    END;

                    SET @sql = N'ALTER TABLE dbo.products DROP COLUMN ' + QUOTENAME(@columnName);
                    EXEC sys.sp_executesql @sql;
                END;
            END;

            COMMIT TRANSACTION;
        END;
        """;

    // The original schema only allowed POS/MANUAL sales, which made every online order fail on save.
    private const string AllowOnlineSalesSql = """
        IF OBJECT_ID(N'dbo.sales', N'U') IS NOT NULL
           AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                           WHERE parent_object_id = OBJECT_ID(N'dbo.sales') AND name = N'CK_sales_source'
                             AND definition LIKE N'%ONLINE%')
        BEGIN
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.sales') AND name = N'CK_sales_source')
                ALTER TABLE dbo.sales DROP CONSTRAINT CK_sales_source;
            ALTER TABLE dbo.sales WITH CHECK ADD CONSTRAINT CK_sales_source CHECK (source IN ('MANUAL', 'POS', 'ONLINE'));
        END;
        """;

    public static Task AllowOnlineSalesAsync(RetailDbContext db, CancellationToken ct = default)
    {
        if (!db.Database.IsSqlServer()) return Task.CompletedTask;
        return db.Database.ExecuteSqlRawAsync(AllowOnlineSalesSql, ct);
    }

    public static Task RemoveProductDatesAsync(RetailDbContext db, CancellationToken ct = default)
    {
        if (!db.Database.IsSqlServer()) return Task.CompletedTask;
        return db.Database.ExecuteSqlRawAsync(RemoveProductDatesSql, ct);
    }
}
