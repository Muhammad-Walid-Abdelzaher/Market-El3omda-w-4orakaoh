USE [Market_El3omda_w_4orakaoh];
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @tables TABLE (TableName sysname, SequenceName sysname, ConstraintName sysname);
INSERT INTO @tables VALUES
('categories','seq_categories_id','DF_categories_id_seq'),
('products','seq_products_id','DF_products_id_seq'),
('inventory','seq_inventory_id','DF_inventory_id_seq'),
('stock_movements','seq_stock_movements_id','DF_stock_movements_id_seq'),
('sales','seq_sales_id','DF_sales_id_seq'),
('sale_items','seq_sale_items_id','DF_sale_items_id_seq'),
('alerts','seq_alerts_id','DF_alerts_id_seq'),
('restocking_tasks','seq_restocking_tasks_id','DF_restocking_tasks_id_seq'),
('shelf_observations','seq_shelf_observations_id','DF_shelf_observations_id_seq'),
('detections','seq_detections_id','DF_detections_id_seq'),
('ai_conversations','seq_ai_conversations_id','DF_ai_conversations_id_seq');
DECLARE @t sysname,@s sysname,@c sysname,@next bigint,@sql nvarchar(max);
DECLARE cur CURSOR LOCAL FAST_FORWARD FOR SELECT TableName,SequenceName,ConstraintName FROM @tables;
OPEN cur; FETCH NEXT FROM cur INTO @t,@s,@c;
WHILE @@FETCH_STATUS=0
BEGIN
  IF OBJECT_ID(N'dbo.'+@s,N'SO') IS NULL
  BEGIN
    SET @next=1;
    SET @sql=N'SELECT @n=ISNULL(MAX(id),0)+1 FROM dbo.'+QUOTENAME(@t)+N';';
    EXEC sys.sp_executesql @sql,N'@n bigint OUTPUT',@n=@next OUTPUT;
    SET @sql=N'CREATE SEQUENCE dbo.'+QUOTENAME(@s)+N' AS int START WITH '+CONVERT(nvarchar(30),@next)+N' INCREMENT BY 1;';
    EXEC sys.sp_executesql @sql;
  END;
  IF NOT EXISTS(SELECT 1 FROM sys.default_constraints WHERE name=@c AND parent_object_id=OBJECT_ID(N'dbo.'+@t+N'))
  BEGIN
    SET @sql=N'ALTER TABLE dbo.'+QUOTENAME(@t)+N' ADD CONSTRAINT '+QUOTENAME(@c)+N' DEFAULT (NEXT VALUE FOR dbo.'+QUOTENAME(@s)+N') FOR id;';
    EXEC sys.sp_executesql @sql;
  END;
  FETCH NEXT FROM cur INTO @t,@s,@c;
END;
CLOSE cur; DEALLOCATE cur;
IF COL_LENGTH('dbo.sales','payment_method') IS NULL ALTER TABLE dbo.sales ADD payment_method varchar(20) NULL;
IF COL_LENGTH('dbo.sales','payment_status') IS NULL ALTER TABLE dbo.sales ADD payment_status varchar(20) NOT NULL CONSTRAINT DF_sales_payment_status DEFAULT 'COMPLETED';
IF COL_LENGTH('dbo.sales','cashier_name') IS NULL ALTER TABLE dbo.sales ADD cashier_name nvarchar(120) NULL;
COMMIT TRANSACTION;
GO
