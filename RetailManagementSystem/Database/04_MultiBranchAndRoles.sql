/* 04_MultiBranchAndRoles.sql
   Additive + idempotent. Takes NO destructive action on business rows.
   Run AFTER 01 and 02, on a BACKUP COPY first.
   Adds: branches, per-branch inventory, branch columns, online-order (delivery) columns,
         receiving tasks, user branch/address, and renames the Identity roles
         Owner -> Admin and StockStaff -> Employee (existing users keep their role).
   Each GO-batch can be re-run safely. */
USE [Market_El3omda_w_4orakaoh];
GO
SET QUOTED_IDENTIFIER ON;
GO
/* 1) branches ------------------------------------------------------------ */
IF OBJECT_ID('dbo.branches','U') IS NULL
CREATE TABLE dbo.branches(
  id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_branches PRIMARY KEY,
  name nvarchar(120) NOT NULL,
  address nvarchar(300) NULL,
  phone varchar(40) NULL,
  is_active bit NOT NULL CONSTRAINT DF_branches_active DEFAULT 1,
  is_main_store bit NOT NULL CONSTRAINT DF_branches_main DEFAULT 0,
  created_at datetime2 NOT NULL CONSTRAINT DF_branches_created DEFAULT SYSDATETIME()
);
GO
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name='UX_branches_name' AND object_id=OBJECT_ID('dbo.branches'))
  CREATE UNIQUE INDEX UX_branches_name ON dbo.branches(name);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name='UX_branches_single_main' AND object_id=OBJECT_ID('dbo.branches'))
  CREATE UNIQUE INDEX UX_branches_single_main ON dbo.branches(is_main_store) WHERE is_main_store=1;
IF NOT EXISTS(SELECT 1 FROM dbo.branches)
  INSERT dbo.branches(name,is_active,is_main_store) VALUES(N'Main Branch',1,1);
GO
/* 2) branch_id columns (nullable first, backfilled to the first/main branch) */
DECLARE @main int=(SELECT TOP 1 id FROM dbo.branches ORDER BY is_main_store DESC,id);
IF COL_LENGTH('dbo.inventory','branch_id') IS NULL ALTER TABLE dbo.inventory ADD branch_id int NULL;
IF COL_LENGTH('dbo.stock_movements','branch_id') IS NULL ALTER TABLE dbo.stock_movements ADD branch_id int NULL;
IF COL_LENGTH('dbo.sales','branch_id') IS NULL ALTER TABLE dbo.sales ADD branch_id int NULL;
IF COL_LENGTH('dbo.alerts','branch_id') IS NULL ALTER TABLE dbo.alerts ADD branch_id int NULL;
IF COL_LENGTH('dbo.restocking_tasks','branch_id') IS NULL ALTER TABLE dbo.restocking_tasks ADD branch_id int NULL;
IF COL_LENGTH('dbo.shelf_observations','branch_id') IS NULL ALTER TABLE dbo.shelf_observations ADD branch_id int NULL;
EXEC sp_executesql N'UPDATE dbo.inventory SET branch_id=@m WHERE branch_id IS NULL',N'@m int',@m=@main;
EXEC sp_executesql N'UPDATE dbo.stock_movements SET branch_id=@m WHERE branch_id IS NULL',N'@m int',@m=@main;
EXEC sp_executesql N'UPDATE dbo.sales SET branch_id=@m WHERE branch_id IS NULL',N'@m int',@m=@main;
EXEC sp_executesql N'UPDATE dbo.alerts SET branch_id=@m WHERE branch_id IS NULL',N'@m int',@m=@main;
EXEC sp_executesql N'UPDATE dbo.restocking_tasks SET branch_id=@m WHERE branch_id IS NULL',N'@m int',@m=@main;
EXEC sp_executesql N'UPDATE dbo.shelf_observations SET branch_id=@m WHERE branch_id IS NULL',N'@m int',@m=@main;
GO
IF EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('dbo.inventory') AND name='branch_id' AND is_nullable=1)
  ALTER TABLE dbo.inventory ALTER COLUMN branch_id int NOT NULL;
GO
/* foreign keys */
IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name='FK_inventory_branch') ALTER TABLE dbo.inventory ADD CONSTRAINT FK_inventory_branch FOREIGN KEY(branch_id) REFERENCES dbo.branches(id);
IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name='FK_stock_movements_branch') ALTER TABLE dbo.stock_movements ADD CONSTRAINT FK_stock_movements_branch FOREIGN KEY(branch_id) REFERENCES dbo.branches(id);
IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name='FK_sales_branch') ALTER TABLE dbo.sales ADD CONSTRAINT FK_sales_branch FOREIGN KEY(branch_id) REFERENCES dbo.branches(id);
IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name='FK_alerts_branch') ALTER TABLE dbo.alerts ADD CONSTRAINT FK_alerts_branch FOREIGN KEY(branch_id) REFERENCES dbo.branches(id);
IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name='FK_restocking_tasks_branch') ALTER TABLE dbo.restocking_tasks ADD CONSTRAINT FK_restocking_tasks_branch FOREIGN KEY(branch_id) REFERENCES dbo.branches(id);
IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name='FK_shelf_observations_branch') ALTER TABLE dbo.shelf_observations ADD CONSTRAINT FK_shelf_observations_branch FOREIGN KEY(branch_id) REFERENCES dbo.branches(id);
GO
/* 3) inventory: one row per (product, branch) instead of one row per product */
IF EXISTS(SELECT 1 FROM sys.indexes WHERE name='UX_inventory_product_id' AND object_id=OBJECT_ID('dbo.inventory'))
  DROP INDEX UX_inventory_product_id ON dbo.inventory;
GO
IF EXISTS(SELECT 1 FROM sys.indexes i
          JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
          WHERE i.object_id=OBJECT_ID('dbo.inventory') AND i.is_unique=1 AND i.is_primary_key=0
          GROUP BY i.index_id HAVING COUNT(*)=1 AND MAX(CASE WHEN ic.column_id=COLUMNPROPERTY(OBJECT_ID('dbo.inventory'),'product_id','ColumnId') THEN 1 ELSE 0 END)=1)
  RAISERROR('A different single-column UNIQUE index on inventory(product_id) still exists. Drop it manually before continuing.',16,1);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name='UX_inventory_product_branch' AND object_id=OBJECT_ID('dbo.inventory'))
  CREATE UNIQUE INDEX UX_inventory_product_branch ON dbo.inventory(product_id,branch_id);
GO
/* 4) online orders (client + delivery) */
IF COL_LENGTH('dbo.sales','customer_id') IS NULL ALTER TABLE dbo.sales ADD customer_id int NULL;
IF COL_LENGTH('dbo.sales','customer_name') IS NULL ALTER TABLE dbo.sales ADD customer_name nvarchar(160) NULL;
IF COL_LENGTH('dbo.sales','customer_phone') IS NULL ALTER TABLE dbo.sales ADD customer_phone varchar(40) NULL;
IF COL_LENGTH('dbo.sales','delivery_address') IS NULL ALTER TABLE dbo.sales ADD delivery_address nvarchar(300) NULL;
IF COL_LENGTH('dbo.sales','delivery_status') IS NULL ALTER TABLE dbo.sales ADD delivery_status varchar(20) NULL;
IF COL_LENGTH('dbo.sales','delivery_user_id') IS NULL ALTER TABLE dbo.sales ADD delivery_user_id int NULL;
IF COL_LENGTH('dbo.sales','delivered_at') IS NULL ALTER TABLE dbo.sales ADD delivered_at datetime2 NULL;
GO
/* 5) receiving tasks (manager assigns, employee executes) */
IF OBJECT_ID('dbo.receiving_tasks','U') IS NULL
CREATE TABLE dbo.receiving_tasks(
  id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_receiving_tasks PRIMARY KEY,
  branch_id int NOT NULL CONSTRAINT FK_receiving_tasks_branch FOREIGN KEY REFERENCES dbo.branches(id),
  product_id int NOT NULL CONSTRAINT FK_receiving_tasks_product FOREIGN KEY REFERENCES dbo.products(id),
  quantity int NOT NULL CONSTRAINT CK_receiving_tasks_qty CHECK(quantity>0),
  batch_number varchar(100) NULL,
  expiration_date date NULL,
  assigned_to_user_id int NOT NULL,
  assigned_to_name nvarchar(160) NOT NULL,
  status varchar(20) NOT NULL CONSTRAINT DF_receiving_tasks_status DEFAULT 'PENDING',
  created_by nvarchar(160) NOT NULL,
  created_at datetime2 NOT NULL CONSTRAINT DF_receiving_tasks_created DEFAULT SYSDATETIME(),
  completed_at datetime2 NULL
);
GO
/* 6) users: branch + address */
IF COL_LENGTH('dbo.AspNetUsers','BranchId') IS NULL ALTER TABLE dbo.AspNetUsers ADD BranchId int NULL;
IF COL_LENGTH('dbo.AspNetUsers','Address') IS NULL ALTER TABLE dbo.AspNetUsers ADD Address nvarchar(300) NULL;
IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name='FK_AspNetUsers_branch') ALTER TABLE dbo.AspNetUsers ADD CONSTRAINT FK_AspNetUsers_branch FOREIGN KEY(BranchId) REFERENCES dbo.branches(id);
GO
/* 7) roles: Owner->Admin, StockStaff->Employee (users keep the same role row) */
IF EXISTS(SELECT 1 FROM dbo.AspNetRoles WHERE NormalizedName='OWNER') AND NOT EXISTS(SELECT 1 FROM dbo.AspNetRoles WHERE NormalizedName='ADMIN')
  UPDATE dbo.AspNetRoles SET Name='Admin',NormalizedName='ADMIN' WHERE NormalizedName='OWNER';
IF EXISTS(SELECT 1 FROM dbo.AspNetRoles WHERE NormalizedName='STOCKSTAFF') AND NOT EXISTS(SELECT 1 FROM dbo.AspNetRoles WHERE NormalizedName='EMPLOYEE')
  UPDATE dbo.AspNetRoles SET Name='Employee',NormalizedName='EMPLOYEE' WHERE NormalizedName='STOCKSTAFF';
GO
/* existing branch staff -> main branch (Admin and Client stay branch-less) */
DECLARE @main int=(SELECT TOP 1 id FROM dbo.branches ORDER BY is_main_store DESC,id);
EXEC sp_executesql N'UPDATE u SET u.BranchId=@m FROM dbo.AspNetUsers u
  WHERE u.BranchId IS NULL AND EXISTS(SELECT 1 FROM dbo.AspNetUserRoles ur JOIN dbo.AspNetRoles r ON r.Id=ur.RoleId
    WHERE ur.UserId=u.Id AND r.NormalizedName IN (''MANAGER'',''CASHIER'',''EMPLOYEE'',''DELIVERY''))',N'@m int',@m=@main;
GO
