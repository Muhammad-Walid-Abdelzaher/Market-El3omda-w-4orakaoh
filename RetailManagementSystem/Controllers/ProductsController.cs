using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using RetailManagementSystem.ViewModels;
using RetailManagementSystem.Services;

namespace RetailManagementSystem.Controllers;
[Authorize(Roles=AppRoles.Manager+","+AppRoles.Cashier)]
public class ProductsController(RetailDbContext db, AuditService audit, ProductSyncService productSync, ProductSyncTrigger syncTrigger, BranchContext branch, IWebHostEnvironment env, ILogger<ProductsController> logger):Controller
{
    [Authorize(Roles=AppRoles.Manager)]
    public async Task<IActionResult> Index(string? q)
    {
        var query=db.Products.Include(p=>p.Category).AsQueryable();
        if(!string.IsNullOrWhiteSpace(q)) query=query.Where(p=>p.Name.Contains(q)|| (p.Barcode!=null&&p.Barcode.Contains(q)) || (p.Sku!=null&&p.Sku.Contains(q)));
        var list=await query.OrderBy(p=>p.Name).ToListAsync();
        await AttachBranchInventoryAsync(list);
        ViewBag.Query=q; return View(list);
    }
    /// <summary>Products are one shared catalog; stock numbers shown here are this branch's only.</summary>
    private async Task AttachBranchInventoryAsync(IEnumerable<Product> products)
    {
        var scope=branch.ScopeBranchId; var ids=products.Select(p=>p.Id).ToList();
        var rows=await db.Inventory.Where(i=>i.BranchId==scope&&ids.Contains(i.ProductId)).ToListAsync();
        foreach(var p in products) p.Inventory=rows.FirstOrDefault(r=>r.ProductId==p.Id);
    }
    [Authorize(Roles=AppRoles.Manager)]
    [HttpGet] public async Task<IActionResult> Create(){ViewBag.Categories=await db.Categories.OrderBy(c=>c.Name).ToListAsync();return View("Form",new ProductFormVm());}
    [Authorize(Roles=AppRoles.Manager)]
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductFormVm vm)
    {
        if (vm.Image == null || vm.Image.Length == 0)
            ModelState.AddModelError(nameof(vm.Image), "Choose a product image before saving.");
        await ValidateProductFormAsync(vm);
        if (!ModelState.IsValid)
        {
            ViewBag.Categories = await db.Categories.ToListAsync();
            return View("Form", vm);
        }

        var barcode = vm.Barcode?.Trim() ?? string.Empty;
        var sku = NormalizeOptional(vm.Sku);
        if (await db.Products.AnyAsync(p => p.Barcode == barcode || (sku != null && p.Sku == sku)))
        {
            ModelState.AddModelError("", "Barcode or SKU already exists.");
            ViewBag.Categories = await db.Categories.ToListAsync();
            return View("Form", vm);
        }

        var imagePath = await SaveImageAsync(vm.Image);
        if (vm.Image != null && imagePath == null) { ViewBag.Categories = await db.Categories.ToListAsync(); return View("Form", vm); }
        var p = new Product
        {
            ImagePath = imagePath,
            Name = vm.Name?.Trim() ?? string.Empty,
            Brand = NormalizeOptional(vm.Brand),
            Sku = sku,
            Barcode = barcode,
            Price = vm.Price,
            PurchasePrice = vm.PurchasePrice,
            Size = vm.Size?.Trim() ?? string.Empty,
            CategoryId = vm.CategoryId,
            Description = NormalizeOptional(vm.Description),
            MinStockLevel = vm.MinStockLevel,
            ShelfLocation = NormalizeOptional(vm.ShelfLocation),
            IsActive = true,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            db.Products.Add(p);
            await db.SaveChangesAsync();
            db.Inventory.Add(new Inventory { ProductId = p.Id, BranchId = branch.RequireUserBranchId(), QuantityInStock = 0, UpdatedAt = DateTime.Now });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Product creation failed for {ProductName}", p.Name);
            DeleteImage(imagePath);
            ModelState.AddModelError(string.Empty, $"Product was not created: {GetSaveFailureReason(ex)}");
            ViewBag.Categories = await db.Categories.OrderBy(c => c.Name).ToListAsync();
            return View("Form", vm);
        }
        await audit.WriteAsync("CREATE", "Product", p.Id.ToString(), p.Name);
        syncTrigger.RequestSync();
        TempData["Success"] = "Product created.";
        return RedirectToAction(nameof(Index));
    }
    [Authorize(Roles=AppRoles.Manager)]
    [HttpGet] public async Task<IActionResult> Edit(int id){var p=await db.Products.FindAsync(id);if(p==null)return NotFound();ViewBag.Categories=await db.Categories.ToListAsync();return View("Form",new ProductFormVm{Id=p.Id,Name=p.Name,Brand=p.Brand,Sku=p.Sku,Barcode=p.Barcode??"",Price=p.Price,PurchasePrice=p.PurchasePrice,Size=p.Size??"",CategoryId=p.CategoryId,Description=p.Description,MinStockLevel=p.MinStockLevel,ShelfLocation=p.ShelfLocation,ExistingImagePath=p.ImagePath});}
    [Authorize(Roles=AppRoles.Manager)]
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ProductFormVm vm)
    {
        if (vm.Id == null) return BadRequest();

        await ValidateProductFormAsync(vm);
        if (!ModelState.IsValid)
        {
            ViewBag.Categories = await db.Categories.ToListAsync();
            return View("Form", vm);
        }

        var p = await db.Products.FindAsync(vm.Id);
        if (p == null) return NotFound();

        var barcode = vm.Barcode.Trim();
        var sku = NormalizeOptional(vm.Sku);
        if (await db.Products.AnyAsync(x => x.Id != p.Id && (x.Barcode == barcode || (sku != null && x.Sku == sku))))
        {
            ModelState.AddModelError("", "Barcode or SKU already exists.");
            ViewBag.Categories = await db.Categories.ToListAsync();
            return View("Form", vm);
        }

        if (vm.Image != null)
        {
            var newImage = await SaveImageAsync(vm.Image);
            if (newImage == null) { vm.ExistingImagePath = p.ImagePath; ViewBag.Categories = await db.Categories.ToListAsync(); return View("Form", vm); }
            DeleteImage(p.ImagePath);
            p.ImagePath = newImage;
        }
        p.Name = vm.Name.Trim();
        p.Brand = NormalizeOptional(vm.Brand);
        p.Sku = sku;
        p.Barcode = barcode;
        p.Price = vm.Price;
        p.PurchasePrice = vm.PurchasePrice;
        p.Size = vm.Size.Trim();
        p.CategoryId = vm.CategoryId;
        p.Description = NormalizeOptional(vm.Description);
        p.MinStockLevel = vm.MinStockLevel;
        p.ShelfLocation = NormalizeOptional(vm.ShelfLocation);
        p.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();
        await audit.WriteAsync("UPDATE", "Product", p.Id.ToString(), $"Price {p.Price}");
        syncTrigger.RequestSync();
        TempData["Success"] = "Product updated.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles=AppRoles.Manager)]
    public async Task<IActionResult> Details(int id)
    {
        var product = await db.Products.Include(p => p.Category).FirstOrDefaultAsync(p => p.Id == id);
        if (product == null) return NotFound();
        await AttachBranchInventoryAsync(new[] { product });
        var scope = branch.ScopeBranchId;

        ViewBag.Movements = await db.StockMovements.Where(m => m.ProductId == id && m.BranchId == scope).OrderByDescending(m => m.CreatedAt).Take(15).ToListAsync();
        ViewBag.Sales = await db.SaleItems.Where(s => s.ProductId == id && s.Sale!.BranchId == scope).Include(s => s.Sale).OrderByDescending(s => s.Sale!.SaleDate).Take(10).ToListAsync();
        return View(product);
    }

    private async Task ValidateProductFormAsync(ProductFormVm vm)
    {
        if (string.IsNullOrWhiteSpace(vm.Name)) ModelState.AddModelError(nameof(vm.Name), "Product name is required.");
        if (string.IsNullOrWhiteSpace(vm.Barcode)) ModelState.AddModelError(nameof(vm.Barcode), "Barcode is required.");
        if (string.IsNullOrWhiteSpace(vm.Size)) ModelState.AddModelError(nameof(vm.Size), "Size is required.");
        if (vm.CategoryId is null || !await db.Categories.AnyAsync(c => c.Id == vm.CategoryId))
            ModelState.AddModelError(nameof(vm.CategoryId), "Choose a valid category.");
    }

    private static string GetSaveFailureReason(Exception exception)
    {
        var root = exception.GetBaseException();
        if (root is SqlException sql)
        {
            var message = sql.Message;
            if (sql.Number is 2601 or 2627)
            {
                if (message.Contains("barcode", StringComparison.OrdinalIgnoreCase)) return "Barcode already exists. Enter a unique barcode.";
                if (message.Contains("sku", StringComparison.OrdinalIgnoreCase)) return "SKU already exists. Enter a unique SKU.";
                return "A value that must be unique already exists. Check the barcode and SKU.";
            }

            if (sql.Number == 515)
            {
                var column = System.Text.RegularExpressions.Regex.Match(message, "column '([^']+)'", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (column.Success)
                {
                    var fieldName = column.Groups[1].Value.ToLowerInvariant() switch
                    {
                        "name" => "product name",
                        "barcode" => "barcode",
                        "size" => "size",
                        "category_id" => "category",
                        "price" => "selling price",
                        "image_path" => "product image",
                        "branch_id" => "branch",
                        _ => column.Groups[1].Value
                    };
                    return $"The {fieldName} field is required and cannot be empty.";
                }
                return "A required product field was empty. Review the product details and try again.";
            }

            if (sql.Number == 547)
            {
                if (message.Contains("category", StringComparison.OrdinalIgnoreCase)) return "The selected category no longer exists. Choose a valid category.";
                if (message.Contains("branch", StringComparison.OrdinalIgnoreCase)) return "Your account is not linked to a valid branch.";
                return "The product references related data that no longer exists. Refresh the form and try again.";
            }

            // Keep the provider's concrete reason for uncommon SQL errors instead of hiding it behind a generic message.
            return message.Length > 350 ? message[..350] + "..." : message;
        }

        if (exception is DbUpdateException)
            return $"Database update failed: {root.Message}";
        return root.Message;
    }

    private static readonly string[] ImageExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    /// <summary>Saves a product image under wwwroot/uploads/products. Returns null (and a model error) if rejected.</summary>
    private async Task<string?> SaveImageAsync(IFormFile? file)
    {
        if (file == null || file.Length == 0) return null;
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!ImageExtensions.Contains(ext)) { ModelState.AddModelError(nameof(ProductFormVm.Image), "Only JPG, PNG or WEBP images are accepted."); return null; }
        if (file.Length > 5 * 1024 * 1024) { ModelState.AddModelError(nameof(ProductFormVm.Image), "Image must be 5 MB or smaller."); return null; }
        var dir = Path.Combine(env.WebRootPath, "uploads", "products");
        Directory.CreateDirectory(dir);
        var name = Guid.NewGuid().ToString("N") + ext;
        await using (var fs = System.IO.File.Create(Path.Combine(dir, name))) await file.CopyToAsync(fs);
        return "/uploads/products/" + name;
    }

    private void DeleteImage(string? path)
    {
        if (string.IsNullOrEmpty(path) || !path.StartsWith("/uploads/products/")) return;
        var full = Path.Combine(env.WebRootPath, path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        try { if (System.IO.File.Exists(full)) System.IO.File.Delete(full); } catch { /* best effort */ }
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    [HttpGet] public async Task<IActionResult> FindByBarcode(string barcode)
    {
        var scope=branch.ScopeBranchId;
        var p=await db.Products.FirstOrDefaultAsync(x=>x.Barcode==barcode&&x.IsActive); if(p==null)return NotFound();
        var available=await db.Inventory.Where(i=>i.ProductId==p.Id&&i.BranchId==scope).Select(i=>(int?)i.QuantityInStock).FirstOrDefaultAsync()??0;
        return Json(new{p.Id,p.Name,p.Barcode,p.Price,Available=available});
    }
    [Authorize(Roles=AppRoles.Manager)]
    [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Deactivate(int id){var p=await db.Products.FindAsync(id);if(p==null)return NotFound();p.IsActive=false;p.UpdatedAt=DateTime.Now;await db.SaveChangesAsync();await audit.WriteAsync("DEACTIVATE", "Product", id.ToString(), p.Name);syncTrigger.RequestSync();TempData["Success"]="Product deactivated; StockVision sync queued.";return RedirectToAction(nameof(Index));}

    [Authorize(Roles=AppRoles.Manager)]
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> SyncToStockVision(CancellationToken ct)
    {
        var result = await productSync.SyncAsync(ct);
        if (result.Error != null)
        {
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index));
        }

        var summary = $"StockVision sync: {result.Created} created, {result.Updated} updated, " +
                      $"{result.SkippedIncomplete} skipped (missing barcode/category/size/price), " +
                      $"{result.SkippedDuplicate} duplicate barcode(s), {result.Failed} failed.";

        if (result.SkippedNames.Count > 0)
            summary += " Skipped: " + string.Join("; ", result.SkippedNames.Take(5)) +
                       (result.SkippedNames.Count > 5 ? "; ..." : string.Empty);

        if (result.Failed > 0)
        {
            summary += " Errors: " + string.Join(" | ", result.Failures.Take(3));
            TempData["Error"] = summary;
        }
        else
        {
            TempData["Success"] = summary;
        }

        await audit.WriteAsync("SYNC_STOCKVISION", "Product", "-", summary);
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles=AppRoles.Manager)]
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var p = await db.Products.FindAsync(id);
        if (p == null) return NotFound();
        bool hasRefs = await db.SaleItems.AnyAsync(x => x.ProductId == id)
            || await db.StockMovements.AnyAsync(x => x.ProductId == id)
            || await db.Detections.AnyAsync(x => x.ProductId == id)
            || await db.RestockingTasks.AnyAsync(x => x.ProductId == id)
            || await db.SalesReturnItems.AnyAsync(x => x.ProductId == id)
            || await db.Alerts.AnyAsync(x => x.ProductId == id)
            || await db.ProductThresholds.AnyAsync(x => x.ProductId == id)
            || await db.ReceivingTasks.AnyAsync(x => x.ProductId == id);
        if (hasRefs)
        {
            TempData["Error"] = "Cannot delete this product because it has related records. Product was not deleted; use Deactivate to preserve history.";
            return RedirectToAction(nameof(Index));
        }

        var inv = await db.Inventory.Where(x => x.ProductId == id).ToListAsync();
        db.Inventory.RemoveRange(inv);
        db.Products.Remove(p);
        await db.SaveChangesAsync();
        DeleteImage(p.ImagePath);
        await audit.WriteAsync("DELETE", "Product", id.ToString(), p.Name);
        TempData["Success"] = "Product deleted.";
        return RedirectToAction(nameof(Index));
    }
}


