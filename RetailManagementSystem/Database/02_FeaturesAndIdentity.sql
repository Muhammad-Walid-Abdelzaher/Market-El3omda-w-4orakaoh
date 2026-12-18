USE [Market_El3omda_w_4orakaoh];
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID('dbo.suppliers','U') IS NULL
CREATE TABLE dbo.suppliers (
 id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_suppliers PRIMARY KEY,
 name nvarchar(160) NOT NULL, contact_name nvarchar(120) NULL, phone nvarchar(40) NULL,
 email nvarchar(160) NULL, address nvarchar(500) NULL,
 is_active bit NOT NULL CONSTRAINT DF_suppliers_active DEFAULT 1,
 created_at datetime2 NOT NULL CONSTRAINT DF_suppliers_created DEFAULT SYSDATETIME()
);
IF OBJECT_ID('dbo.sales_returns','U') IS NULL
CREATE TABLE dbo.sales_returns (
 id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_sales_returns PRIMARY KEY,
 sale_id int NOT NULL, return_date datetime2 NOT NULL CONSTRAINT DF_return_date DEFAULT SYSDATETIME(),
 refund_amount float NOT NULL, refund_method varchar(20) NOT NULL,
 processed_by nvarchar(160) NOT NULL,
 CONSTRAINT FK_return_sale FOREIGN KEY(sale_id) REFERENCES dbo.sales(id),
 CONSTRAINT CK_return_amount CHECK(refund_amount>=0),
 CONSTRAINT CK_return_method CHECK(refund_method IN ('CASH','CARD','STORE_CREDIT'))
);
IF OBJECT_ID('dbo.sales_return_items','U') IS NULL
CREATE TABLE dbo.sales_return_items (
 id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_return_items PRIMARY KEY,
 sales_return_id int NOT NULL, sale_item_id int NOT NULL, product_id int NOT NULL,
 quantity int NOT NULL, restore_stock bit NOT NULL, unit_price float NOT NULL,
 CONSTRAINT FK_ri_return FOREIGN KEY(sales_return_id) REFERENCES dbo.sales_returns(id),
 CONSTRAINT FK_ri_sale_item FOREIGN KEY(sale_item_id) REFERENCES dbo.sale_items(id),
 CONSTRAINT FK_ri_product FOREIGN KEY(product_id) REFERENCES dbo.products(id),
 CONSTRAINT CK_ri_qty CHECK(quantity>0)
);
IF OBJECT_ID('dbo.audit_logs','U') IS NULL
CREATE TABLE dbo.audit_logs (
 id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_audit_logs PRIMARY KEY,
 user_id nvarchar(100) NOT NULL, user_name nvarchar(160) NOT NULL,
 action nvarchar(100) NOT NULL, entity_name nvarchar(100) NOT NULL,
 entity_id nvarchar(100) NULL, details nvarchar(max) NULL,
 created_at datetime2 NOT NULL CONSTRAINT DF_audit_created DEFAULT SYSDATETIME()
);
IF OBJECT_ID('dbo.product_thresholds','U') IS NULL
CREATE TABLE dbo.product_thresholds (
 id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_product_thresholds PRIMARY KEY,
 product_id int NULL, category_id int NULL, warning_quantity int NOT NULL,
 updated_at datetime2 NOT NULL CONSTRAINT DF_threshold_updated DEFAULT SYSDATETIME(),
 CONSTRAINT FK_threshold_product FOREIGN KEY(product_id) REFERENCES dbo.products(id),
 CONSTRAINT FK_threshold_category FOREIGN KEY(category_id) REFERENCES dbo.categories(id),
 CONSTRAINT CK_threshold_target CHECK((product_id IS NOT NULL AND category_id IS NULL) OR (product_id IS NULL AND category_id IS NOT NULL)),
 CONSTRAINT CK_threshold_qty CHECK(warning_quantity>=0)
);

IF EXISTS (SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id=t.user_type_id WHERE c.object_id=OBJECT_ID('dbo.detections') AND c.name='label' AND t.name='varchar') ALTER TABLE dbo.detections ALTER COLUMN label nvarchar(200) NOT NULL;
IF COL_LENGTH('dbo.alerts','acknowledged_by') IS NULL ALTER TABLE dbo.alerts ADD acknowledged_by nvarchar(160) NULL;
IF COL_LENGTH('dbo.alerts','acknowledged_at') IS NULL ALTER TABLE dbo.alerts ADD acknowledged_at datetime2 NULL;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name='UX_product_threshold_product' AND object_id=OBJECT_ID('dbo.product_thresholds')) CREATE UNIQUE INDEX UX_product_threshold_product ON dbo.product_thresholds(product_id) WHERE product_id IS NOT NULL;
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name='UX_product_threshold_category' AND object_id=OBJECT_ID('dbo.product_thresholds')) CREATE UNIQUE INDEX UX_product_threshold_category ON dbo.product_thresholds(category_id) WHERE category_id IS NOT NULL;
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name='IX_sales_returns_sale_id' AND object_id=OBJECT_ID('dbo.sales_returns')) CREATE INDEX IX_sales_returns_sale_id ON dbo.sales_returns(sale_id);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name='IX_sales_return_items_sale_item_id' AND object_id=OBJECT_ID('dbo.sales_return_items')) CREATE INDEX IX_sales_return_items_sale_item_id ON dbo.sales_return_items(sale_item_id);

IF OBJECT_ID('dbo.AspNetRoles','U') IS NULL CREATE TABLE dbo.AspNetRoles (
 Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_AspNetRoles PRIMARY KEY,
 Name nvarchar(256) NULL, NormalizedName nvarchar(256) NULL, ConcurrencyStamp nvarchar(max) NULL);
IF OBJECT_ID('dbo.AspNetUsers','U') IS NULL CREATE TABLE dbo.AspNetUsers (
 Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_AspNetUsers PRIMARY KEY,
 FullName nvarchar(160) NOT NULL CONSTRAINT DF_AspNetUsers_FullName DEFAULT N'',
 UserName nvarchar(256) NULL, NormalizedUserName nvarchar(256) NULL, Email nvarchar(256) NULL,
 NormalizedEmail nvarchar(256) NULL, EmailConfirmed bit NOT NULL, PasswordHash nvarchar(max) NULL,
 SecurityStamp nvarchar(max) NULL, ConcurrencyStamp nvarchar(max) NULL, PhoneNumber nvarchar(max) NULL,
 PhoneNumberConfirmed bit NOT NULL, TwoFactorEnabled bit NOT NULL, LockoutEnd datetimeoffset NULL,
 LockoutEnabled bit NOT NULL, AccessFailedCount int NOT NULL);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name='RoleNameIndex' AND object_id=OBJECT_ID('dbo.AspNetRoles')) CREATE UNIQUE INDEX RoleNameIndex ON dbo.AspNetRoles(NormalizedName) WHERE NormalizedName IS NOT NULL;
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name='UserNameIndex' AND object_id=OBJECT_ID('dbo.AspNetUsers')) CREATE UNIQUE INDEX UserNameIndex ON dbo.AspNetUsers(NormalizedUserName) WHERE NormalizedUserName IS NOT NULL;
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name='EmailIndex' AND object_id=OBJECT_ID('dbo.AspNetUsers')) CREATE INDEX EmailIndex ON dbo.AspNetUsers(NormalizedEmail);
IF OBJECT_ID('dbo.AspNetUserClaims','U') IS NULL CREATE TABLE dbo.AspNetUserClaims (Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_AspNetUserClaims PRIMARY KEY, UserId int NOT NULL, ClaimType nvarchar(max) NULL, ClaimValue nvarchar(max) NULL, CONSTRAINT FK_AspNetUserClaims_Users FOREIGN KEY(UserId) REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE);
IF OBJECT_ID('dbo.AspNetRoleClaims','U') IS NULL CREATE TABLE dbo.AspNetRoleClaims (Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_AspNetRoleClaims PRIMARY KEY, RoleId int NOT NULL, ClaimType nvarchar(max) NULL, ClaimValue nvarchar(max) NULL, CONSTRAINT FK_AspNetRoleClaims_Roles FOREIGN KEY(RoleId) REFERENCES dbo.AspNetRoles(Id) ON DELETE CASCADE);
IF OBJECT_ID('dbo.AspNetUserLogins','U') IS NULL CREATE TABLE dbo.AspNetUserLogins (LoginProvider nvarchar(128) NOT NULL, ProviderKey nvarchar(128) NOT NULL, ProviderDisplayName nvarchar(max) NULL, UserId int NOT NULL, CONSTRAINT PK_AspNetUserLogins PRIMARY KEY(LoginProvider,ProviderKey), CONSTRAINT FK_AspNetUserLogins_Users FOREIGN KEY(UserId) REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE);
IF OBJECT_ID('dbo.AspNetUserRoles','U') IS NULL CREATE TABLE dbo.AspNetUserRoles (UserId int NOT NULL, RoleId int NOT NULL, CONSTRAINT PK_AspNetUserRoles PRIMARY KEY(UserId,RoleId), CONSTRAINT FK_AspNetUserRoles_Users FOREIGN KEY(UserId) REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE, CONSTRAINT FK_AspNetUserRoles_Roles FOREIGN KEY(RoleId) REFERENCES dbo.AspNetRoles(Id) ON DELETE CASCADE);
IF OBJECT_ID('dbo.AspNetUserTokens','U') IS NULL CREATE TABLE dbo.AspNetUserTokens (UserId int NOT NULL, LoginProvider nvarchar(128) NOT NULL, Name nvarchar(128) NOT NULL, Value nvarchar(max) NULL, CONSTRAINT PK_AspNetUserTokens PRIMARY KEY(UserId,LoginProvider,Name), CONSTRAINT FK_AspNetUserTokens_Users FOREIGN KEY(UserId) REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name='IX_AspNetUserClaims_UserId' AND object_id=OBJECT_ID('dbo.AspNetUserClaims')) CREATE INDEX IX_AspNetUserClaims_UserId ON dbo.AspNetUserClaims(UserId);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name='IX_AspNetRoleClaims_RoleId' AND object_id=OBJECT_ID('dbo.AspNetRoleClaims')) CREATE INDEX IX_AspNetRoleClaims_RoleId ON dbo.AspNetRoleClaims(RoleId);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name='IX_AspNetUserRoles_RoleId' AND object_id=OBJECT_ID('dbo.AspNetUserRoles')) CREATE INDEX IX_AspNetUserRoles_RoleId ON dbo.AspNetUserRoles(RoleId);
COMMIT TRANSACTION;
GO
PRINT 'Additive tables created or already existed. Existing business rows were not deleted.';
