IF DB_ID(N'Market_El3omda_w_4orakaoh') IS NULL
BEGIN
	CREATE DATABASE Market_El3omda_w_4orakaoh;
END;
GO

USE Market_El3omda_w_4orakaoh;
GO

IF OBJECT_ID(N'categories', N'U') IS NULL 
BEGIN
	CREATE TABLE categories(
		id			INTEGER NOT NULL,
		name		NVARCHAR(100) NOT NULL,
		description TEXT NULL,
		created_at  DATETIME NOT NULL CONSTRAINT DF_categories_created_at DEFAULT SYSDATETIME(),

		CONSTRAINT PK_categories	  PRIMARY KEY (id),
		CONSTRAINT UQ_categories_name UNIQUE (name)
	);
END;
GO

IF OBJECT_ID(N'products', N'U') IS NULL
BEGIN
	CREATE TABLE products (
		id				INTEGER NOT NULL,
		name			NVARCHAR(200) NOT NULL, 
		brand			VARCHAR(100) NULL,
		sku				VARCHAR(50) NULL, 
		barcode			VARCHAR(50) NULL,
		price			FLOAT NOT NULL,
		purchase_price  FLOAT NOT NULL	  CONSTRAINT DF_products_purchase_price DEFAULT 0,
		size			VARCHAR(100) NULL,
		category_id		INTEGER NULL,
		description		TEXT NULL,
		image_path		VARCHAR(500) NULL,
		min_stock_level INTEGER NOT NULL  CONSTRAINT DF_products_min_stock	    DEFAULT 10,
		shelf_location  VARCHAR(100) NULL,
		is_active		BIT NOT NULL	  CONSTRAINT DF_products_is_active		DEFAULT 1, 
		created_at		DATETIME NOT NULL CONSTRAINT DF_products_created_at		DEFAULT SYSDATETIME(),
		updated_at		DATETIME NOT NULL CONSTRAINT DF_products_updated_at		DEFAULT SYSDATETIME(),
		production_date DATE NOT NULL,
		expiration_date DATE NOT NULL,

		CONSTRAINT PK_products			 PRIMARY KEY (id),
		CONSTRAINT FK_products_category  FOREIGN KEY (category_id) REFERENCES categories (id),
		CONSTRAINT CK_products_price	 CHECK (price >= 0),
		CONSTRAINT CK_products_cost		 CHECK (purchase_price >= 0),
		CONSTRAINT CK_products_min_stock CHECK (min_stock_level >= 0),
		CONSTRAINT CK_products_date		 CHECK (Expiration_Date > Production_Date)
	);
END;
GO

IF OBJECT_ID(N'inventory', N'U') IS NULL
BEGIN
	CREATE TABLE inventory(
		id				  INTEGER NOT NULL,
		product_id		  INTEGER NOT NULL,
		quantity_in_stock INTEGER NOT NULL  CONSTRAINT DF_inventory_qty		   DEFAULT 0,
		quantity_on_shelf INTEGER NULL,
		last_counted_at	  DATETIME NULL,
		updated_at		  DATETIME NOT NULL CONSTRAINT DF_inventory_updated_at DEFAULT SYSDATETIME(),

		CONSTRAINT PK_inventory			PRIMARY KEY (id),
		CONSTRAINT FK_inventory_product FOREIGN KEY (product_id) REFERENCES products (id),
		CONSTRAINT CK_inventory_qty     CHECK (quantity_in_stock >= 0),   
		CONSTRAINT CK_inventory_shelf   CHECK (quantity_on_shelf IS NULL OR quantity_on_shelf >= 0)
	);
END;
GO

IF OBJECT_ID(N'stock_movements', N'U') IS NULL
BEGIN
	CREATE TABLE stock_movements(
		id				INTEGER NOT NULL,
		product_id		INTEGER NOT NULL,
		movement_type	VARCHAR(20) NOT NULL,
		quantity		INTEGER NOT NULL,
		reason			TEXT NULL,
		reference		VARCHAR(100) NULL,
		unit_cost		FLOAT NOT NULL    CONSTRAINT DF_stock_movements_unit_cost  DEFAULT 0,
		batch_number	VARCHAR(100) NULL,
		employee		VARCHAR(120) NULL,
		created_at		DATETIME NOT NULL CONSTRAINT DF_stock_movements_created_at DEFAULT SYSDATETIME(),
		expiration_date DATETIME NULL,

		CONSTRAINT PK_stock_movements			PRIMARY KEY (id),
		CONSTRAINT FK_stock_movements_product	FOREIGN KEY (product_id) REFERENCES products (id),
		CONSTRAINT CK_stock_movements_type		CHECK (movement_type IN ('RECEIVE', 'DELIVERY', 'SALE', 'WASTE', 'ADJUSTMENT', 'RETURN')),
		CONSTRAINT CK_stock_movements_qty		CHECK (quantity <> 0),
		CONSTRAINT CK_stock_movements_unit_cost CHECK (unit_cost >= 0)
	);
END;
GO

IF OBJECT_ID(N'sales', N'U') IS NULL
BEGIN
	CREATE TABLE sales (
	    id			 INTEGER NOT NULL,
	    sale_date	 DATETIME NOT NULL CONSTRAINT DF_sales_date DEFAULT SYSDATETIME(),
	    total_amount FLOAT NOT NULL,
	    source		 VARCHAR(20) NOT NULL,
	    notes		 TEXT NULL,
	    created_at	 DATETIME NOT NULL CONSTRAINT DF_sales_created_at DEFAULT SYSDATETIME(),

		CONSTRAINT PK_sales		   PRIMARY KEY (id),
		CONSTRAINT CK_sales_total  CHECK (total_amount >= 0),
		CONSTRAINT CK_sales_source CHECK (source IN ('MANUAL','POS'))
	);
END;
GO

IF OBJECT_ID(N'sale_items', N'U') IS NULL
BEGIN
	CREATE TABLE sale_items (
	    id		   INTEGER NOT NULL,
	    sale_id    INTEGER NOT NULL,
	    product_id INTEGER NOT NULL,
	    quantity   INTEGER NOT NULL,
	    unit_price FLOAT NOT NULL,
	    subtotal   FLOAT NOT NULL,

		CONSTRAINT PK_sale_items			PRIMARY KEY (id),
		CONSTRAINT FK_sale_items_sale_id	FOREIGN KEY (sale_id)    REFERENCES sales (id),
		CONSTRAINT FK_sale_items_product_id FOREIGN KEY (product_id) REFERENCES products (id),
		CONSTRAINT CK_sale_items_qty		CHECK (quantity > 0),
		CONSTRAINT CK_sale_items_price		CHECK (unit_price >= 0 AND subtotal >= 0),
		CONSTRAINT CK_sale_items_total		CHECK (subtotal = quantity * unit_price)
	);
END;
GO

IF OBJECT_ID(N'alerts', N'U') IS NULL
BEGIN
	CREATE TABLE alerts (
	    id		    INTEGER NOT NULL,
	    product_id  INTEGER NULL,
	    alert_type  VARCHAR(30) NOT NULL, 
	    severity    VARCHAR(10) NOT NULL,
	    message     TEXT NOT NULL,
	    is_resolved BIT NOT NULL	  CONSTRAINT DF_alerts_is_resolved DEFAULT 0,
	    created_at  DATETIME NOT NULL CONSTRAINT DF_alerts_created_at  DEFAULT SYSDATETIME(),
	    resolved_at DATETIME NULL,

		CONSTRAINT PK_alerts			PRIMARY KEY (id),
		CONSTRAINT FK_alerts_product_id FOREIGN KEY (product_id) REFERENCES products (id),
		CONSTRAINT CK_alerts_severity   CHECK (severity IN ('LOW', 'MEDIUM', 'HIGH', 'CRITICAL'))
	);
END;
GO

IF OBJECT_ID(N'restocking_tasks', N'U') IS NULL
BEGIN
	CREATE TABLE restocking_tasks (
	    id				INTEGER NOT NULL,
	    product_id		INTEGER NOT NULL,
	    quantity_needed INTEGER NOT NULL,
	    priority		VARCHAR(10) NOT NULL CONSTRAINT DF_restocking_priority   DEFAULT 'MEDIUM',
	    status			VARCHAR(20) NOT NULL CONSTRAINT DF_restocking_status     DEFAULT 'PENDING',
	    source			VARCHAR(30) NOT NULL CONSTRAINT DF_restocking_source     DEFAULT 'MANUAL',
	    assigned_to		VARCHAR(100) NULL,
	    created_at		DATETIME NOT NULL	 CONSTRAINT DF_restocking_created_at DEFAULT SYSDATETIME(),
	    completed_at	DATETIME NULL,

		CONSTRAINT PK_restocking_tasks			  PRIMARY KEY (id),
		CONSTRAINT FK_restocking_tasks_product_id FOREIGN KEY (product_id) REFERENCES products (id),
		CONSTRAINT CK_restocking_tasks_qty		  CHECK (quantity_needed > 0),
		CONSTRAINT CK_restocking_tasks_priority   CHECK (priority IN ('LOW', 'MEDIUM', 'HIGH', 'URGENT')),
		CONSTRAINT CK_restocking_tasks_status	  CHECK (status IN ('PENDING', 'IN_PROGRESS', 'COMPLETED', 'CANCELLED'))
	);
END;
GO

IF OBJECT_ID(N'shelf_observations', N'U') IS NULL
BEGIN
	CREATE TABLE shelf_observations (
	    id			   INTEGER NOT NULL,
	    image_path	   NVARCHAR(500) NOT NULL,
	    shelf_location NVARCHAR(100) NULL,
	    status		   VARCHAR(20) NOT NULL CONSTRAINT DF_shelf_obs_status		DEFAULT 'PENDING',
	    notes		   TEXT NULL,
	    captured_at	   DATETIME NOT NULL    CONSTRAINT DF_shelf_obs_captured_at DEFAULT SYSDATETIME(),
	    processed_at   DATETIME NULL,

		CONSTRAINT PK_shelf_observations		PRIMARY KEY (id),
		CONSTRAINT CK_shelf_observations_status CHECK (status IN ('PENDING', 'PROCESSING', 'COMPLETED', 'FAILED'))
	);
END;
GO

IF OBJECT_ID(N'detections', N'U') IS NULL
BEGIN
	CREATE TABLE detections (
	    id				  INTEGER NOT NULL,
	    observation_id	  INTEGER NOT NULL,
	    product_id		  INTEGER NULL,
	    label			  VARCHAR(200) NOT NULL,
	    confidence		  FLOAT NOT NULL,
	    bbox_x			  FLOAT NOT NULL,
	    bbox_y			  FLOAT NOT NULL,
	    bbox_width		  FLOAT NOT NULL,
	    bbox_height		  FLOAT NOT NULL,
	    status			  VARCHAR(20) NOT NULL,
	    verified_quantity INTEGER NULL,
	    employee_notes	  TEXT NULL,
	    reviewed_at		  DATETIME NULL,
		
		CONSTRAINT PK_detections				PRIMARY KEY (id),
		CONSTRAINT FK_detections_observation_id FOREIGN KEY (observation_id) REFERENCES shelf_observations (id),
		CONSTRAINT FK_detections_product_id		FOREIGN KEY (product_id)	 REFERENCES products (id),
		CONSTRAINT CK_detections_confidence		CHECK (confidence BETWEEN 0 AND 1),
		CONSTRAINT CK_detections_bbox			CHECK (bbox_x >= 0 AND bbox_y >= 0 AND bbox_width >= 0 AND bbox_height >= 0),
		CONSTRAINT CK_detections_status			CHECK (status IN ('PENDING', 'CONFIRMED', 'CORRECTED', 'REJECTED')),
		CONSTRAINT CK_detections_verified		CHECK (verified_quantity IS NULL OR verified_quantity >= 0)
	);
END;
GO

IF OBJECT_ID(N'ai_conversations', N'U') IS NULL
BEGIN
	CREATE TABLE ai_conversations (
	    id		   INTEGER NOT NULL,
	    session_id VARCHAR(50) NOT NULL,
	    role	   VARCHAR(20) NOT NULL,
	    content    TEXT NOT NULL,
	    tool_calls TEXT NULL,
	    created_at DATETIME NOT NULL CONSTRAINT DF_ai_conversations_created_at DEFAULT SYSDATETIME(),

		CONSTRAINT PK_ai_conversations		PRIMARY KEY (id),
		CONSTRAINT CK_ai_conversations_role CHECK (role IN ('user','assistant','system'))
	);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_products_barcode' AND object_id = OBJECT_ID(N'products'))
BEGIN
	CREATE UNIQUE INDEX UX_products_barcode
		ON products (barcode) WHERE barcode IS NOT NULL;
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_products_sku' AND object_id = OBJECT_ID(N'products'))
BEGIN
	CREATE UNIQUE INDEX UX_products_sku
		ON products (sku) WHERE sku IS NOT NULL;
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_products_name' AND object_id = OBJECT_ID(N'products'))
BEGIN
	CREATE INDEX IX_products_name
		ON products (name) INCLUDE (barcode, price, is_active);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_products_category_id' AND object_id = OBJECT_ID(N'products'))
BEGIN
	CREATE INDEX IX_products_category_id
		ON products (category_id);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_inventory_product_id' AND object_id = OBJECT_ID(N'inventory'))
BEGIN
	CREATE UNIQUE INDEX UX_inventory_product_id
		ON inventory (product_id) INCLUDE (quantity_in_stock, quantity_on_shelf);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_stock_movements_product_id' AND object_id = OBJECT_ID(N'stock_movements'))
BEGIN
	CREATE INDEX IX_stock_movements_product_id
	    ON stock_movements (product_id);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_stock_movements_movement_type' AND object_id = OBJECT_ID(N'stock_movements'))
BEGIN
	CREATE INDEX IX_stock_movements_movement_type
		ON stock_movements (movement_type);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_stock_movements_expiration' AND object_id = OBJECT_ID(N'stock_movements'))
BEGIN
	CREATE INDEX IX_stock_movements_expiration 
		ON stock_movements (expiration_date) INCLUDE (product_id, batch_number, quantity) WHERE expiration_date IS NOT NULL;
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_sale_items_sale_id' AND object_id = OBJECT_ID(N'sale_items'))
BEGIN
	CREATE INDEX IX_sale_items_sale_id ON
		sale_items (sale_id);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_sale_items_product_id' AND object_id = OBJECT_ID(N'sale_items'))
BEGIN
	CREATE INDEX IX_sale_items_product_id
		ON sale_items (product_id);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_alerts_product_id' AND object_id = OBJECT_ID(N'alerts'))
BEGIN
	CREATE INDEX IX_alerts_product_id
		ON alerts (product_id);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_alerts_is_resolved' AND object_id = OBJECT_ID(N'alerts'))
BEGIN
	CREATE INDEX IX_alerts_is_resolved
		ON alerts (is_resolved);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_restocking_tasks_product_id' AND object_id = OBJECT_ID(N'restocking_tasks'))
BEGIN
	CREATE INDEX IX_restocking_tasks_product_id
		ON restocking_tasks (product_id);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_detections_observation_id' AND object_id = OBJECT_ID(N'detections'))
BEGIN
	CREATE INDEX IX_detections_observation_id
		ON detections (observation_id);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_detections_product_id' AND object_id = OBJECT_ID(N'detections'))
BEGIN
	CREATE INDEX IX_detections_product_id
		ON detections (product_id);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ai_conversations_session_id' AND object_id = OBJECT_ID(N'ai_conversations'))
BEGIN
	CREATE INDEX IX_ai_conversations_session_id
		ON ai_conversations (session_id);
END;
GO
