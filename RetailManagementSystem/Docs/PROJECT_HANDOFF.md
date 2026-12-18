# تقرير تسليم المشروع (Project Handoff)

> **الغرض:** ملف مرجعي سريع لأي جلسة عمل جديدة. اقرأه أولاً قبل أي تعديل.
> **تاريخ التحرير:** 2026-12-13
> **المصدر:** فحص فعلي للكود والملفات على الجهاز (مش ذاكرة).
> **للجلسة الجديدة:** ابدأ بقراءة هذا الملف + `README.md` + `Docs/REQUIREMENTS_STATUS.md` + `Docs/TEST_PLAN.md`.

---

## 1) فكرة المشروع في سطر واحد

نظام إدارة محل/سوبر ماركت (Retail Management System) مبني بـ **ASP.NET Core MVC + SQL Server**، وبيتكامل مع خدمة **Computer Vision خارجية اسمها StockVision-AI** (Python/FastAPI) عبر **HTTP فقط** لتحليل صور الأرفف، **والذكاء الاصطناعي اقتراح للمراجعة البشرية ولا يغيّر المخزون تلقائيًا**.

---

## 2) قرار معماري أساسي: مشروعان منفصلان (مش مشروع واحد)

| | المشروع | التقنية | مكانه على الجهاز |
|---|---|---|---|
| 1 | **RetailManagementSystem (MVC)** | ASP.NET Core MVC، C#، .NET 10، EF Core 10، SQL Server، Identity | `C:\Users\Mohamed Ahmed\Desktop\RetailManagementSystem` (هو الـ workspace الحالي) |
| 2 | **StockVision-AI** | Python 3.10+، FastAPI، SQLAlchemy، SQLite، YOLO (Ultralytics)، RapidOCR، React | `C:\Users\Mohamed Ahmed\Desktop\StockVision-AI-main` (**خارج مجلد الـ workspace**) |

**قواعد لا يجوز كسرها:**
- لا ندمج الكودين، ولا ننسخ كود Python داخل MVC.
- لا نعدّل كود StockVision إلا بطلب صريح من المستخدم.
- التكامل الوحيد: `HttpClient` على `StockVision:BaseUrl` (افتراضيًا `http://127.0.0.1:8000`). **ممنوع hardcode للـ URL.**
- **SQL Server هو مصدر الحقيقة** لكل بيانات المتجر (منتجات، مخزون، مبيعات، مرتجعات، ...).
- StockVision له **SQLite خاصة به** (`backend\stockvision.db`) لبياناته/تحليلاته فقط. **لا يوجد تكامل قواعد بيانات** بين النظامين.
- ممنوع استخدام `/api/sales` بتاع StockVision للمبيعات. كل مبيعات MVC تتم داخل SQL Server Transaction.
- **نتائج الـ AI اقتراحات فقط.** ممنوع أي تغيير تلقائي في المخزون أو كميات الرف بناءً عليها.

---

## 3) تشغيل المشروع (خطوات مجرّبة/موثّقة)

### 3.1 MVC
```powershell
cd "C:\Users\Mohamed Ahmed\Desktop\RetailManagementSystem"
dotnet restore
dotnet build
dotnet run
```
- الروابط (من `Properties\launchSettings.json`): `https://localhost:49885` و `http://localhost:49886`.
- أول دخول: `/Account/Login` → **Create first owner account** (متاح فقط لما جدول المستخدمين فاضي). أول مستخدم بياخد دور `Owner`.
- قاعدة البيانات في `appsettings.json`:
  `Server=(localdb)\MSSQLLocalDB;Database=Market_El3omda_w_4orakaoh;Trusted_Connection=True;MultipleActiveResultSets=True;TrustServerCertificate=True;`
- **لا يوجد** `EnsureCreated` / `EnsureDeleted` / Migrations تلقائية. السكربتات SQL هي المسؤولة.

### 3.2 StockVision-AI (منفصل، في terminal تاني)
```powershell
cd "C:\Users\Mohamed Ahmed\Desktop\StockVision-AI-main\backend"
.\.venv\Scripts\Activate.ps1        # الـ venv موجود بالفعل
python -m uvicorn app.main:app --reload
```
- يشتغل على `http://127.0.0.1:8000`، والـ docs على `/docs`، والـ health على `/health`.
- الصور المرفوعة بتتحفظ في `backend\uploads\shelf-analysis\` وبتتقدّم كـ static على `/uploads/...`.
- لو الموديل رجّع `503 YOLO weights were not found` → شوف القسم 9 (تم حلّها).

---

## 4) قاعدة البيانات (SQL Server)

### 4.1 الوضع
- القاعدة الأساسية: **`Market_El3omda_w_4orakaoh`**.
- الجداول الأصلية **11 جدول**: `categories`, `products`, `inventory`, `stock_movements`, `sales`, `sale_items`, `alerts`, `restocking_tasks`, `shelf_observations`, `detections`, `ai_conversations`.
- المفاتيح الأصلية **int عادي بدون IDENTITY** → تمت إضافة **Sequences + DEFAULT constraints** لتوليد IDs جديدة فوق أعلى ID موجود.
- جدول `sales` الأصلي ماكانش فيه `payment_method` / `payment_status` / `cashier_name` → تمت إضافتهم في السكربت الإضافي.

### 4.2 سكربتات `Database\`
1. `00_OriginalSchema_Reference.sql` — **فقط لقاعدة جديدة فاضية** (نسخة schema-only من الملف الأصلي).
2. `01_AdditiveSetup.sql` — Sequences/Defaults للـ 11 جدول + أعمدة الدفع في `sales`. **Additive/idempotent**.
3. `02_FeaturesAndIdentity.sql` — جداول جديدة: `suppliers`, `purchase_orders`, `purchase_order_items`, `sales_returns`, `sales_return_items`, `audit_logs`, `product_thresholds` + كل جداول Identity (`AspNetUsers` ... إلخ) + أعمدة Acknowledge في `alerts`. **Additive/idempotent**.
4. `SQL_SAFETY.md` — تحذيرات.

### 4.3 قواعد سلامة البيانات (مهمة جدًا)
- **ممنوع SQL مدمّر.** الملف الكامل اللي المستخدم رفعه فيه قسم `TESTING ONLY` فيه `DELETE` على بيانات حقيقية → **لا يُنفّذ أبدًا** على قاعدة فيها بيانات.
- أي تغيير في الـ schema يكون **إضافي فقط** (additive)، مع الحفاظ على الجداول/الصفوف/الـ IDs الموجودة.
- اختبر على نسخة/backup قبل أي تنفيذ.

---

## 5) الكيانات والعلاقات (EF Core)

الملف: `Models\Entities.cs`، والمابنج: `Data\RetailDbContext.cs` (كل الجداول بأسماء snake_case وأعمدة snake_case).

- `Category` 1—* `Product`
- `Product` 1—1 `Inventory` (`QuantityInStock` = إجمالي المخزون، `QuantityOnShelf` = كمية الرف **المسجلة يدويًا**، `LastCountedAt`)
- `Product` 1—* `StockMovement` (RECEIVE / SALE / RETURN / ...)
- `Sale` 1—* `SaleItem`
- `Alert` (LOW_SHELF / OUT_OF_SHELF ... + Acknowledge/Resolve)
- `RestockingTask`
- `Supplier` 1—* `PurchaseOrder` 1—* `PurchaseOrderItem`
- `SalesReturn` 1—* `SalesReturnItem` (مرتبط بـ SaleItem الأصلي)
- `ProductThreshold` (ProductId أو CategoryId + WarningQuantity)
- `AuditLog`
- `ShelfObservation` 1—* `Detection`
- `ApplicationUser : IdentityUser<int>` + `FullName`
- `AiConversation` — جدول قديم موجود لكن **لا يوجد AI assistant service** بيستخدمه.

---

## 6) الـ Workflows الأساسية (وأين الكود)

### 6.1 POS / Checkout (القلب المالي)
- `Controllers\PosController.cs` + `Services\PosService.cs`.
- `PosService.CheckoutAsync`:
  - `BeginTransaction(IsolationLevel.Serializable)`.
  - تجميع نفس المنتج (group by)، التحقق من `IsActive`، والتحقق من كفاية المخزون.
  - قبول `CASH` أو `CARD` فقط (تسجيل طريقة الدفع، **مش بوابة دفع حقيقية**).
  - إنشاء `Sale` + `SaleItem` + خصم `Inventory.QuantityInStock` + خصم `QuantityOnShelf` لو مش NULL + `StockMovement` سالب.
  - `Commit` مرة واحدة؛ أي فشل → rollback.
- البحث بالباركود: `GET /Products/FindByBarcode?barcode=...` (يرجّع JSON: `id, name, barcode, price, available`).
- الواجهة: `Views\Pos\Index.cshtml` + `wwwroot\js\pos.js`.
  - سلة JS: إضافة/تعديل كمية/حذف/إجمالي.
  - **كاميرا الجهاز لقراءة الباركود**: يستخدم `BarcodeDetector` لو متاح (Android/ChromeOS/macOS)، وإلا **fallback تلقائي بـ ZXing** من `wwwroot\lib\zxing.min.js` (نسخة محلية، بدون CDN) — كده بيشتغل على Chrome/Edge/Firefox/Safari على Windows كمان. المحرك بيتحمّل عند الطلب كمان لو الـ script tag مش موجود (صفحة قديمة cached). يحتاج HTTPS أو localhost + إذن كاميرا. رسائل خطأ واضحة لكل حالة (رفض إذن/مفيش كاميرا/مشغولة/متصفح غير مدعوم).
  - سكانر USB يشتغل كأنه كيبورد (إدخال يدوي/Enter).
- إيصال قابل للطباعة في `Views\Pos\Receipt.cshtml`.

### 6.2 المخزون
- `Controllers\InventoryController.cs` + `Services\InventoryService.cs`.
- `ReceiveAsync`: transaction Serializable → زيادة `QuantityInStock` + `StockMovement` نوع `RECEIVE` (UnitCost, Batch, Expiry, Employee).
- تحديث **Verified shelf quantity** يدويًا + `LastCountedAt`، وبعده **يتم فحص التنبيهات تلقائيًا** لنفس المنتج.

### 6.3 التنبيهات (Alerts)
- `Controllers\AlertsController.cs`.
- التنبيهات **مبنية على `QuantityOnShelf` المسجّلة بواسطة الموظف**، مش على الـ AI ولا على كاميرا live.
- `LOW_SHELF` لو الكمية ≤ العتبة، `OUT_OF_SHELF` (CRITICAL) لو صفر.
- **Storage cross-check**: لو إجمالي المخزون > 0 → الرسالة توصي بإعادة تعبئة من المخزن؛ لو = 0 → توصي بعمل Purchase Order.
- لو `QuantityOnShelf` = NULL → المنتج **يُتخطّى** (مش تخمين).
- Acknowledge / Resolve (مع المستخدم والوقت) + Audit.

### 6.4 العتبات
- `Controllers\ThresholdsController.cs` + `product_thresholds`.
- الأولوية: **Product threshold** ثم **Category threshold** ثم `Product.MinStockLevel`.

### 6.5 الموردين وأوامر الشراء
- `Controllers\SuppliersController.cs`, `Controllers\PurchaseOrdersController.cs`.
- PO workflow: `PENDING → RECEIVED` (Receive all → يزوّد المخزون + حركة RECEIVE) أو `CANCELLED`.
- **قيد معروف:** شاشة الإنشاء الحالية تدعم **سطر منتج واحد** لكل أمر شراء.

### 6.6 المرتجعات
- `Controllers\ReturnsController.cs`.
- مرتبط بفاتورة بيع أصلية و`saleItemId`، بيمنع تجاوز الكمية المباعة/المرتجعة سابقًا (server-side).
- يسجّل `RefundMethod` + `RefundAmount`، وفيه خيار `RestoreStock` (لو المنتج قابل لإعادة البيع) + حركة `RETURN`.
- **مفيش refund API خارجي** (الدفع محلي فقط).

### 6.7 التقارير والتحليلات
- `Controllers\ReportsController.cs`.
- مبيعات بفلاتر (من/إلى/كاشير) + تصدير CSV.
- تقرير مخزون + تصدير CSV.
- Analytics: إجماليات يومية، Top sellers، Slow movers.
- **ناقص:** PDF / XLSX / رسوم بيانية تفاعلية / تجميع أسبوعي-شهري.

### 6.8 Audit Log
- `Services\AuditService.cs` + `audit_logs`.
- يغطي العمليات المهمة (منتجات، فئات، مخزون، بيع، تنبيهات، PO، مرتجعات، مراجعة AI)، **مش كل قراءة/تغيير**، ومفيش retention/immutability.

### 6.9 Identity والأدوار
- `Program.cs`: Identity + Cookie auth + **FallbackPolicy = يتطلب تسجيل دخول لكل شيء افتراضيًا**.
- الأدوار: `Owner`, `Manager`, `Cashier`, `StockStaff` (بتتنشأ عند بدء التشغيل لو مش موجودة).
- مصفوفة الوصول الحالية (من `[Authorize]` في الكونترولرز):

| الكونترولر | الأدوار |
|---|---|
| Users | Owner |
| Reports / AuditLogs / Suppliers / Thresholds / Categories | Owner, Manager |
| Products | عرض/بحث للكل، الإنشاء/التعديل/Deactivate/Delete لـ Owner, Manager |
| Inventory / Restocking / PurchaseOrders / ShelfVision | Owner, Manager, StockStaff |
| Pos / Returns | Owner, Manager, Cashier |
| Alerts | عرض للكل، Acknowledge/Refresh لـ Owner, Manager, StockStaff |
| Account / Culture / Home | AllowAnonymous |

- الحذف الفعلي للمنتج (`ProductsController.Delete`) **مسموح فقط لو مفيش أي سجلات مرتبطة** (SaleItems, StockMovements, PurchaseOrderItems, Detections, RestockingTasks, SalesReturnItems, Alerts, ProductThresholds). غير كده → رسالة: استخدم **Deactivate** للحفاظ على التاريخ.
- حذف الفئة ممنوع لو فيه منتجات مرتبطة.

### 6.10 الحماية
- `AutoValidateAntiforgeryToken` **global filter** في `Program.cs` لكل POST. لازم كل `<form method="post">` فيه `@Html.AntiForgeryToken()`.
- كلمات المرور: Identity hashing، Lockout بعد 5 محاولات/10 دقائق، PasswordLength=8 مع digit/upper/lower.
- Cookie: HttpOnly, SameSite=Lax, SecurePolicy حسب البيئة, 8 ساعات SlidingExpiration.

### 6.11 مزامنة المنتجات إلى StockVision (اتضافت 2026-12-13)
- الاتجاه: **SQL Server → StockVision فقط** (one-way). SQL Server يفضل المصدر الوحيد للحقيقة.
- الكود: `Services\ProductSyncService.cs` + `StockVisionClient.GetProductsAsync/CreateProductAsync`.
- **تلقائي بالكامل:** `Services\ProductSyncBackgroundService.cs` (Hosted Service) + `Services\ProductSyncTrigger.cs`:
  - بيعمل Sync مرة تلقائيًا بعد بدء تشغيل الموقع.
  - وبينفذ Sync تاني تلقائيًا بعد **إنشاء أو تعديل أي منتج** (مع debounce 3 ثوانٍ وتجميع الطلبات المتكررة في تشغيل واحد).
  - وفيه **فحص دوري كل 10 دقائق** كشبكة أمان (مثلًا لو StockVision كان مقفول وقت الـ startup).
  - أي فشل (مثلًا StockVision مش شغال) بيتسجل في اللوج **ولا يوقف الموقع**؛ أول ما StockVision يرجع، أي تعديل/إنشاء منتج جديد يعيد المزامنة.
- الزر الموجود: صفحة **Products** → زر **“Sync now”** (Owner/Manager فقط) — **اختياري** لإعادة المحاولة فورًا بدل انتظار التعديل التالي.
- السلوك:
  - يقرأ منتجات StockVision الحالية (`GET /api/products`) ويقارن بالـ **Barcode** (case-insensitive).
  - ينشئ المنتجات **النشطة** غير الموجودة عبر `POST /api/products` (payload snake_case: `name, brand, barcode, category, size, purchase_price, selling_price, minimum_stock`).
  - **لا يحدّث** منتجًا موجودًا (StockVision ماعندهاش PUT/PATCH للمنتجات)، ولا يحذف أي شيء، ولا يكتب في SQL Server.
  - يتخطى أي منتج ناقص: Barcode/Category/Size/Price>0 (StockVision بيرفضه أصلًا). الباركود المكرر في StockVision (حتى لو منتج غير نشط) يتحسب “already existed” لو رجع 409.
  - النتيجة تظهر كرسالة نجاح/خطأ + تتسجل في `audit_logs` باسم `SYNC_STOCKVISION`.
- **تنفيذ أول مزامنة فعلي (2026-12-13):** 5 منتجات اتضافت في كتالوج StockVision؛ منتج **Oreo** اتخطى لأنه **بدون Category**. إعادة التشغيل كانت idempotent: 0 created / 5 already existed.
- **التحقق من اكتمال الكتالوج عند الإضافة/التعديل (2026-12-13):** `ProductFormVm` بقى **إلزاميًا** فيه: `Barcode`، `Size`، `CategoryId`، و`Price > 0` (نفس متطلبات `POST /api/products`)، مع التحقق إن القسم موجود فعلًا. كده أي منتج جديد هيتزامن تلقائيًا بدون “incomplete”. لو المستخدم عايز تخفيف شرط الباركود/الحجم مستقبلًا، يتعدل في `ViewModels/ViewModels.cs` + `Views/Products/Form.cshtml`.
- ملاحظة: المزامنة تحسّن **مطابقة OCR** فقط لو النص المقروء يطابق `name`/`brand`/`barcode`. لو أسماء MVC عربية والـ OCR إنجليزي، المطابقة غالبًا تفضل Unknown.

---

## 7) تكامل MVC ↔ StockVision (التفاصيل الفعلية)

### 7.1 الكود
- `Services\StockVisionClient.cs` — Typed HttpClient مسجّل في `Program.cs` مع `BaseAddress` من config و`Timeout = 90s`.
  - `AnalyzeAsync(stream, fileName, contentType, shelfLocation, confidence)`.
  - `GetAnalysesAsync()` — موجود في الـ client لكن **غير مستخدم حاليًا** (الـ History في MVC من SQL Server).
  - `BaseAddress` + `ResolveUrl(...)` لتحويل الروابط النسبية.
  - `ExtractError(...)` بيقرأ `detail` أو `message` من JSON الخطأ.
- `Controllers\ShelfVisionController.cs`.

### 7.2 الـ API المستخدم
- `POST http://127.0.0.1:8000/api/vision/analyze`
  - multipart form: `file` (إلزامي), `shelf_location` (اختياري ≤100), `confidence` (0.01–1.0، default 0.25).
  - 201 ومحتوى الاستجابة يشمل: `image_url`, `annotated_image_url`, `image_width`, `image_height`, `model`, `detection_mode`, `model_semantics`, `inventory_effect`, `total_detections`, `matched_products`, `detections[]`, `temporal_change`, `analysis_id`, `shelf_location`, `captured_at`.
  - كل `detection`: `bbox` بصيغة **`[x1, y1, x2, y2]` بالبكسل**، `label`, `class_id`, `confidence`, `model_label`, `classification_status`, `texts`, `ocr_conf`, `mean_ocr_conf`, `matched_product`, `product_match_score`.
- `GET /api/vision/analyses` — سجل التحليلات في StockVision.
- الصور متاحة من StockVision نفسه على `/uploads/shelf-analysis/...` (نسبية) → الـ MVC بيعمل resolve ضد `BaseUrl`. **الـ MVC مش بيستضيف صور الـ AI.**

### 7.3 الـ flow داخل MVC
1. `GET /ShelfVision/Analyze` → form (صورة + ShelfLocation + Confidence + تأكيد إن الصورة للرف فقط).
2. Validate: صورة مطلوبة، ≤15MB، امتدادات `.jpg/.jpeg/.png/.webp` فقط، وMIME type الصح بيتبعت.
3. استدعاء StockVision → parse → حفظ:
   - `ShelfObservation` (`ImagePath` = resolved annotated URL, `Notes` = **الـ JSON الخام كامل**).
   - `Detection` لكل كشف (bbox يتم **تطبيعه** 0..1 بقسمته على `image_width/image_height` لأن الـ API بيرجّع pixels؛ فيه fallbacks دفاعية لو الصيغة مختلفة).
4. صفحة `Result`: الصورة annotated + **Raw API response (JSON)** + زر Review.
5. صفحة `Review`: لكل detection → `CONFIRMED` / `CORRECTED` / `REJECTED` + `VerifiedQuantity` + `EmployeeNotes` + `ReviewedAt` (Action: `UpdateDetection`) + Audit.
6. `History`: آخر 50 observation من SQL Server. `Index`: آخر 10.
- **قاعدة الأمان:** مفيش أي تحديث لـ `Inventory` أو `QuantityOnShelf` من التحليل أو المراجعة.

### 7.4 المقارنة الزمنية (`temporal_change`)
- تتولّد **داخل StockVision** فقط، وبتشتغل لما تبعت **نفس `shelf_location`** بالحرف، ويكون فيه تحليل سابق **بصورة + detections قابلة للقراءة**.
- أول صورة للرف → `enabled: false` (مفيش baseline). **ملاحظة:** StockVision بيكتب رسالة `Set a shelf location...` حتى لو انت كاتبها — مجرد صياغة عندهم، مش خطأ عندك.
- شكل النتيجة: `enabled`, `method`, `alignment_available`, `unchanged_count`, `disappeared_count`, `newly_visible_count`, `disappeared[]`, `newly_visible[]`, `unchanged[]`, `summary`, وأحيانًا `baseline_analysis_id` + `elapsed_seconds`.
- الخوارزمية عندهم: ORB + RANSAC homography + Hungarian assignment + IoU + مركز المسافة + تشابه OCR + HSV histogram.
- **MVC بيعرضها دلوقتي في بانل واضح** اسمه “Temporal comparison” في صفحتي `Result` و`Review` (partial: `Views\ShelfVision\_TemporalChange.cshtml`): بيعرض summary + عدد (No longer detected / Newly detected / Matched) + جدول بالعناصر اللي اختفت/ظهرت. لو أول صورة: بيوضح إن مفيش مقارنة لسه. الـ JSON الخام لسه موجود كمرجع.
- **مهم:** المقارنة بتقارن **عدد الكشوفات (detections)** مش المنتجات الفعلية. لو الموديل كشف 17 مربع في الصورة الأولى و4 بس في التانية، هيقول “16 اختفوا” حتى لو الرف زي ما هو. ولو الصورة التانية رجّعت 0 كشوفات، النتيجة هتكون “0 disappeared / 0 newly visible”.

---

## 8) StockVision-AI: ما يجب معرفته عنه

- **Backend:** `backend\app\` (`main.py`, `config.py`, `database.py`, `routers\entries.py`, `routers\vision.py`, `cv\shelf_analysis.py`, `models\`, `schemas\`).
- **Frontend (اختياري):** `frontend\` React/Vite على `:5173`، بيعمل proxy لـ `/api`.
- **DB:** SQLite `backend\stockvision.db` (بتتعمل تلقائيًا عند التشغيل). لها كتالوج منتجاتها الخاص.
- **Endpoints:** `/health`, `/docs`, `/api/products`, `/api/products/barcode/{barcode}`, `/api/inventory`, `/api/inventory/receive`, `/api/sales`, `/api/vision/analyze`, `/api/vision/analyses`, `/uploads/...`.
- **الموديل:** YOLO (Ultralytics) — checkpoint بـ **class واحد عام اسمه `object`**. يعني هو **يحدد أماكن/مربعات المنتجات فقط**، مش هوية المنتج.
- **الهوية:** بتيجي من **RapidOCR** لقROPS + مطابقة مع كتالوج StockVision (SKU/Barcode exact، ثم Name/Brand exact، ثم Fuzzy بـ RapidFuzz بحدود صارمة) → ممكن تفضل `Unknown`.
- **مهم:** كتالوج StockVision مستقل عن كتالوج MVC → في الغالب `label = Unknown` حتى لو الصورة واضحة. **يوجد الآن one-way sync** من MVC → StockVision (زر في صفحة Products)، لكنه ينشئ المنتجات الناقصة فقط ولا يحدّث الموجود.
- **Temporal change** كما في 7.4.
- **config:** `YOLO_MODEL_PATH = "models/best.pt"` و`BASE_DIR = backend`. البيئة من `.env` (مش موجود حاليًا) أو الافتراضيات.
- فيه أطلال/أصول قديمة في جذر المشروع: `shelf_ocr_model\` (نموذج OCR متدرّب + metrics)، `fine_tuned_ocr.pth`، `OCR Model.ipynb`، `try.py`, `m.py`, `CV_MODEL_DESCRIPTION.md`، `images\` (صور/نتائج للتجربة). **الباك-إند الحالي بيستخدم RapidOCR، مش الـ fine-tuned checkpoint.**

### نتيجة موثّقة (تم اختبارها في 2026-12-13)
- بعد إصلاح الأوزان: `POST /api/vision/analyze` رجّع **201** مع 6 detections + annotated image.
- رفع صورة تانية لنفس `shelf_location` رجّع `temporal_change.enabled = true` مع `5 disappeared` و`1 unchanged`.
- تم حذف بيانات الاختبار (2 observations + صورهم) بعد التجربة.

---

## 9) مشكلة الـ 503 (تم حلها) — لا تعيد إصلاحها

**الخطأ:** `StockVision returned 503: YOLO weights were not found... backend\models\best.pt`

**السبب:** الأوزان كانت موجودة في `StockVision-AI-main\computer_vision\models\yolo\best.pt` بينما StockVision بيدوّر في `backend\models\best.pt`.

**الحل المطبّق:** نسخ الملف إلى `backend\models\best.pt` (بدون تعديل كود). تحقق: الموديل بيتحمّل `LOADED OK`.

**لو تكرر:**
1. تأكد إن `backend\models\best.pt` موجود.
2. أو أنشئ `backend\.env` فيه `YOLO_MODEL_PATH=<مسار مطلق أو نسبي>`.
3. أعد تشغيل uvicorn.
- ملاحظة: فشل `lru_cache` في `get_yolo_model` **مش بيتخزن**، فأول طلب بعد توفر الملف يشتغل غالبًا بدون restart.

---

## 10) النواقص المعروفة (كن صريحًا بشأنها)

- مفيش بوابة دفع حقيقية (Cash/Card مجرد تسجيل).
- التنبيهات **مش** event-driven من الكاميرا، ومفيش scheduler (تشتغل عند حفظ كمية الرف أو بضغط زر).
- التقارير CSV/جداول فقط، مفيش PDF/XLSX/charts.
- الواجهة أغلبها إنجليزي؛ تبديل AR بيضبط culture و RTL بس الترجمة ناقصة.
- المزامنة one-way فقط (MVC → StockVision) وبالإنشاء فقط، مفيش تحديث/حذف/استيراد عكسي.
- مفيش backup/restore تلقائي، ولا دليل توافر 99.5%، ولا اختبار حمل.
- مفيش multi-branch/terminal management.
- NFR الخصوصية (منع تخزين وجوه العملاء) **غير محقّق تقنيًا** — الاعتماد على تأكيد الموظف إن الصورة للرف فقط.
- الامتثال الضريبي/الفاتورة الإلكترونية المصرية غير مُتحقق.
- PO بسطر واحد، مفيش partial receiving.
- حذف المنتج مقصود إنه مقيّد.

---

## 11) حالة التحقق (Verified vs Not Verified)

**تم فعليًا:**
- `dotnet build` نجح بعد آخر التعديلات: **0 Errors، 6 Warnings** (NuGet vulnerability فقط).
- إصلاح 503 والتحقق منه بـ HTTP 201 فعلي + temporal_change.
- `dotnet build` اتعمل بعد إضافة كاميرا POS كذلك بنجاح.
- إصلاح `Save review` (كان 400 مع PENDING): `dotnet build` نجح **0 Errors** بعد التعديل (2026-12-13) — لكن يحتاج **إعادة تشغيل التطبيق** واختبار ضغط الزر فعليًا.
- إضافة بانل “Temporal comparison” مرئي في `Result` و`Review` (2026-12-13): `dotnet build` نجح **0 Errors** — لم يتم اختباره بصريًا في المتصفح بعد (يحتاج تسجيل دخول).
- مزامنة المنتجات (2026-12-13): اتنفذت **فعليًا عبر نفس `ProductSyncService`** (harness مؤقت) → **5 created / 1 skipped (Oreo بدون Category) / 0 failed**، وإعادة التشغيل أعطت **0 created / 5 already existed**. `GET /api/products` أكد وجود 5 منتجات. زر الواجهة نفسه لم يتم ضغطه (يحتاج تسجيل دخول).
- المزامنة التلقائية (2026-12-13): تم تشغيل الموقع على بورت مؤقت ورصد اللوج: **“Automatic StockVision catalog sync: 0 created, 5 already existed, 1 incomplete, 0 failed.”** — يعني أول Sync تلقائي بعد startup اشتغل بنجاح.
- إلزامية حقول الكتالوج في Add/Edit Product (2026-12-13): `dotnet build` نجح **0 Errors** — وتم التحقق من الـ DataAnnotations فعليًا بـ `Validator.TryValidateObject`: فورم ناقص (Barcode/Size/Category/Price) رجّع **4 errors**، وفورم مكتمل رجّع **0 errors**. لم يتم اختبار الفورم بصريًا في المتصفح (يحتاج تسجيل دخول).
- كاميرا POS (2026-12-13): أضيف fallback ZXing محلي (`wwwroot/lib/zxing.min.js`) + كشف الحاجة ليه عند الطلب. تم التحقق في متصفح Chromium فعلي (ويندوز، `BarcodeDetector` غير متاح فيه):
  - ZXing فكّ صورة EAN-13 حقيقية ورجّع `1234567890128`.
  - تمت محاكاة كاميرا كاملة (canvas → `captureStream` → video) وZXing قرأ الباركود وأضاف المنتج للسلة تلقائيًا، والإجمالي اتحدّث.
  - الباركود الثابت قدام الكاميرا **بيتضاف مرة واحدة**؛ ولما يختفي أكتر من ~1.2 ثانية ويرجع تاني بيتضاف مرة تانية (تم اختبار الحالتين).
  - تم اختبار: رفض إذن الكاميرا (رسالة واضحة)، والضغط على Stop أثناء انتظار الإذن (المسار/التراك بيتقفل صح).
  - `dotnet build` **0 Errors**، والملفات تُخدم من الموقع الحي (pos.js وzxing.min.js → HTTP 200).
- **سبب حقيقي اتكشف (2026-12-13)**: أغلب باركودات المنتجات في القاعدة EAN-13 بـ **رقم تحقق (check digit) غلط** — مثال: `6223001234567` (رقم التحقق الصح `...2`) و`6281007123456` (الصح `...7`)، بينما `8858784830397` صحيح. ZXing الصارم كان **يرفض** الباركود الغلط بصمت ويرجّع “No MultiFormat Readers…”، فالمستخدم يشوف الكاميرا شغالة ولا يحصل أي شيء.
- **الإصلاح**: fallback داخل `pos.js` — لو الفحص الصارم فشل، يُفعَّل مرة واحدة `checkChecksum` المتساهل في قاعدة EAN داخل ZXing، ثم يُعاد فك نفس الإطار. الباركود الصحيح يفضل يتحقق صارم أولًا.
- **تحسين التغذية الراجعة**: سطر حالة جديد `#cameraStatus` داخل صندوق الكاميرا (يُنشأ تلقائيًا من JS لو الصفحة قديمة) يعرض: “Starting…/Camera ready/Scanning… N frames checked/Barcode read: CODE…/Added…/Barcode CODE was read, but not found”.
- **تحقق فعلي (harness DOM على التطبيق الشغال)**: باركود `6223001234567` (تحقق غلط) اتقرأ واتضاف للسلة (12.50 EGP)، وبعد إبعاده وإرجاعه اتضاف تاني (qty 2 = 25.00)، وOreo `8858784830397` اتقرأ صارم (الإجمالي 45.00)، وStop نظّف الحالة وأغلق tracks، **بلا أخطاء console**. وحالة باركود مش في الكتالوج ظهرت رسالة صريحة: “Barcode 6281007123457 was read, but Barcode not found in the product catalog.” وحالة مفيش باركود: “Scanning… 5 frames checked”. (الharness ملف مؤقت اتشال بعد الاختبار؛ الصفحة الحقيقية تحتاج تسجيل دخول لم تُختبر بصريًا).
  - ملاحظة: باركودات المستخدم المطبوعة/المولّدة من أرقام الكتالوج دي لازم تتقرأ بالـ fallback الجديد؛ المنتجات الحقيقية بباركود سليم تُقرأ صارم عادي.
- **رجوع المشكلة وإصلاحها (2026-12-14)**: إعادة كتابة/تحسين حلقة فحص الكاميرا في `pos.js` لاحقًا (2026-12-13 11:48 PM) شالت بالغلط نداء `enableLenientEanChecksum()` من مسار `catch`، فبقى الفحص صارم دائمًا وبيرفض باركودات الكتالوج ذات رقم التحقق الغلط — الكاميرا تفتح وتعدّ فريمات لكن مايتضافش أي منتج. تم إرجاع الـ fallback (صارم أولًا → تساهل مرة واحدة → إعادة فك نفس الإطار)، وتقوية `nativeDetectorAvailable` (مايفترضش إن `BarcodeDetector` موجودة كدالة)، وأي فشل غير متوقع في `startCamera` بقى يظهر في سطر الحالة بدل رفض Promise صامت.
- **تحقق E2E فعلي على التطبيق الشغال (2026-12-14)** بمحاكاة كاميرا (`canvas → captureStream → video`) وباركود `6223001234567` (تحقق غلط): **قبل الإصلاح** — “no barcode found in 20 frames” وصفر منتجات؛ **بعد الإصلاح** — اتقرأ واتضاف مرة واحدة (10.00 EGP) بدون تكرار بعد 7 ثواني إضافية، وباركود التحقق السليم `6223001234562` اتقرأ صارم عادي، **بلا أخطاء console**. (ملف الـ harness ونسخة ما قبل الإصلاح كانوا مؤقتين واتشالوا.)

**لم يتم (لا تدّعي غير ذلك):**
- تشغيل runtime كامل مقابل SQL Server (المستخدم ذكر مشكلة SQL Server سابقًا).
- اختبار كاميرا **حية** (مفيش كاميرا في بيئة الاختبار) — تم التحقق من فك باركود حقيقي من صورة EAN-13 بنفس مكتبة ZXing، ومن مسار رفض إذن الكاميرا ورسالته. باقي التجربة النهائية بكاميرا حقيقية عند المستخدم.
- اختبارات NFR (زمن، حمل، توافر، backup/restore).

---

## 12) دروس/مصائد واجهتنا (توفير وقت)

1. `bbox` من StockVision **مصفوفة pixels** مش object → لازم تطبيع.
2. روابط الصور من StockVision **نسبية** (`/uploads/...`) → لازم resolve ضد BaseUrl.
3. الـ Antiforgery فلتر **global** → أي POST form جديد لازمه `@Html.AntiForgeryToken()` وإلا يفشل.
4. كاميرا المتصفح تحتاج HTTPS/localhost + إذن؛ `BarcodeDetector` مش متاح على Windows desktop، وعشان كده فيه **fallback ZXing محلي** (`wwwroot/lib/zxing.min.js`).
5. ZXing بيرفض باركود EAN/UPC لو **رقم التحقق** غلط ويرجّع NotFound صامت — حل الـ prototype `checkChecksum` fallback ضروري لأرقام الكتالوج دي.
6. `shelf_location` لازم يكون **متطابق حرفيًا** عشان المقارنة الزمنية تشتغل.
7. أول صورة لرف: `temporal_change` غير متاح (طبيعي)، ورسالة StockVision المضللة مش خطأ.
8. الموديل class واحد `object` → متوقع أسماء Unknown إلا لو StockVision عنده كتالوج مطابق.
9. `bin/`, `obj/`, `.vs/` موجودة ومستثناة في `.gitignore`؛ **المجلد ليس git repo** (مفيش `.git`).
10. StockVision خارج الـ workspace → في جلسة جديدة هتحتاج تقرأ ملفاته من المسار المطلق.
11. **Save review كان بيرجّع 400 (صفحة فاضية) لو الـ Status سايبه `PENDING`** لأن الـ action كان بيرفض أي حالة غير CONFIRMED/CORRECTED/REJECTED. اتصلح (2026-12-13): بقى يقبل PENDING (يحفظ ملاحظات/كمية بدون قرار) + رسائل TempData نجاح/خطأ + تحديد `selected` بشكل صريح في الـ View.

---

## 13) نقاط تحسين مقترحة (لو المستخدم طلب)

- عرض `temporal_change` في MVC بشكل واضح (ظهر/اختفى/لم يتغير) بدل JSON خام.
- مزامنة/ربط منتجات MVC مع كتالوج StockVision (اتعملت نسخة إنشاء one-way؛ ممكن مستقبلًا إضافة تحديث/إعادة مزامنة تلقائية لو المستخدم طلب).
- إضافة charts/PDF/XLSX للتقارير.
- ترجمة الواجهة للعربي بالكامل.
- scheduler لفحص التنبيهات (بدون كاميرا) كل X دقيقة.

---

## 14) تفضيلات التواصل مع المستخدم

- المستخدم بيتكلم **عربي (مصري)** ويفضّل شرح **بسيط وغير تقني**.
- لا تدّعي نجاح build/اختبار قبل تشغيله فعلاً.
- لا تعدّل StockVision-AI إلا بطلب صريح.
- لا SQL مدمّر، وإضافي فقط.
- أي إصلاح: اذكر الملفات المعدّلة + ما تم التحقق منه فعليًا.

---

## 15) Checklist بداية جلسة جديدة

- [ ] اقرأ هذا الملف كامل.
- [ ] `git status` غير متاح (مش repo) → اعتمد على فحص الملفات.
- [ ] تأكد من حالة البناء: `dotnet build`.
- [ ] تأكد إن SQL Server/LocalDB شغال قبل تشغيل MVC.
- [ ] تأكد إن StockVision شغال: `Invoke-WebRequest http://127.0.0.1:8000/health`.
- [ ] قبل أي تعديل SQL: راجع `Database\SQL_SAFETY.md`.
- [ ] قبل أي تعديل على التكامل: راجع `Services\StockVisionClient.cs` و`Controllers\ShelfVisionController.cs`.
- [ ] حدّث هذا الملف بعد أي تغيير جوهري.
