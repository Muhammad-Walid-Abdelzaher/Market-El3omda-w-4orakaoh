using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using RetailManagementSystem.Services;
using RetailManagementSystem.ViewModels;

namespace RetailManagementSystem.Controllers;
/// <summary>Manager-only. Everything here is limited to the manager's own branch.</summary>
[Authorize(Roles=AppRoles.Manager)]
public class InventoryController(RetailDbContext db,InventoryService inventory,AuditService audit,BranchContext branch,UserManager<ApplicationUser> users):Controller
{
    public async Task<IActionResult> Index(string? q)
    {
        var scope=branch.ScopeBranchId;
        // Every active catalog product is listed; one this branch has never received shows as 0 = out of stock.
        var products=db.Products.Where(p=>p.IsActive);
        if(!string.IsNullOrWhiteSpace(q))products=products.Where(p=>p.Name.Contains(q)||(p.Barcode!=null&&p.Barcode.Contains(q)));
        var list=await products.OrderBy(p=>p.Name).ToListAsync();
        var ids=list.Select(p=>p.Id).ToList();
        var rows=await db.Inventory.Where(i=>i.BranchId==scope&&ids.Contains(i.ProductId)).ToDictionaryAsync(i=>i.ProductId);
        var model=list.Select(p=>{var r=rows.GetValueOrDefault(p.Id)??new Inventory{ProductId=p.Id,BranchId=scope??0,QuantityInStock=0,UpdatedAt=p.UpdatedAt};r.Product=p;return r;}).ToList();
        ViewBag.Query=q;
        ViewBag.PendingReceiving=await db.ReceivingTasks.Include(t=>t.Product).Where(t=>t.BranchId==scope&&t.Status=="PENDING").OrderByDescending(t=>t.CreatedAt).ToListAsync();
        return View(model);
    }

    [HttpGet] public async Task<IActionResult> Receive(){await FillReceiveAsync();return View(new ReceiveStockVm());}

    /// <summary>
    /// Pick an employee of this branch => a receiving task is created for them and they confirm it from "My tasks".
    /// Leave the employee empty => the manager receives the stock right now.
    /// </summary>
    [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Receive(ReceiveStockVm vm)
    {
        var branchId=branch.RequireUserBranchId();
        if(!ModelState.IsValid){await FillReceiveAsync();return View(vm);}
        try
        {
            if(!await db.Products.AnyAsync(p=>p.Id==vm.ProductId&&p.IsActive)) throw new InvalidOperationException("Product not found or inactive.");
            if(vm.AssignedEmployeeId.HasValue)
            {
                var emp=await BranchEmployees().FirstOrDefaultAsync(u=>u.Id==vm.AssignedEmployeeId.Value) ?? throw new InvalidOperationException("Choose an employee from your branch.");
                var task=new ReceivingTask{BranchId=branchId,ProductId=vm.ProductId,Quantity=vm.Quantity,BatchNumber=vm.BatchNumber,ExpirationDate=vm.ExpirationDate,AssignedToUserId=emp.Id,AssignedToName=emp.FullName,Status="PENDING",CreatedBy=User.Identity?.Name??"Manager",CreatedAt=DateTime.Now};
                db.ReceivingTasks.Add(task);await db.SaveChangesAsync();
                await audit.WriteAsync("ASSIGN_RECEIVE","ReceivingTask",task.Id.ToString(),$"Product {vm.ProductId}; qty {vm.Quantity}; to {emp.UserName}");
                TempData["Success"]=$"Receiving task assigned to {emp.FullName}. Stock is added once they confirm it.";
            }
            else
            {
                await inventory.ReceiveAsync(branchId,vm.ProductId,vm.Quantity,vm.BatchNumber,User.Identity?.Name??"Manager",vm.ExpirationDate);
                await audit.WriteAsync("RECEIVE","Inventory",vm.ProductId.ToString(),$"Branch {branchId}; quantity {vm.Quantity}");
                TempData["Success"]="Stock received successfully.";
            }
            return RedirectToAction(nameof(Index));
        }
        catch(Exception ex){ModelState.AddModelError("",ex.Message);await FillReceiveAsync();return View(vm);}
    }

    [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> CancelReceiving(int id)
    {
        var scope=branch.ScopeBranchId;
        var t=await db.ReceivingTasks.FirstOrDefaultAsync(x=>x.Id==id&&x.BranchId==scope&&x.Status=="PENDING");if(t==null)return NotFound();
        t.Status="CANCELLED";await db.SaveChangesAsync();await audit.WriteAsync("CANCEL_RECEIVE","ReceivingTask",id.ToString());
        TempData["Success"]="Receiving task cancelled.";return RedirectToAction(nameof(Index));
    }

    [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> UpdateShelfQuantity(int productId,int quantityOnShelf)
    {
        var branchId=branch.RequireUserBranchId();
        if(quantityOnShelf<0)return BadRequest();
        var inventoryRow=await db.Inventory.Include(x=>x.Product).ThenInclude(p=>p!.Category).SingleOrDefaultAsync(x=>x.ProductId==productId&&x.BranchId==branchId);
        if(inventoryRow==null)return NotFound();
        if(quantityOnShelf>inventoryRow.QuantityInStock){TempData["Error"]="Shelf quantity cannot exceed total stock.";return RedirectToAction(nameof(Index));}
        inventoryRow.QuantityOnShelf=quantityOnShelf;inventoryRow.LastCountedAt=DateTime.Now;inventoryRow.UpdatedAt=DateTime.Now;
        await db.SaveChangesAsync();
        await audit.WriteAsync("SHELF_COUNT","Inventory",productId.ToString(),$"Branch {branchId}; verified shelf quantity {quantityOnShelf}");
        await RefreshShelfAlertsForProductAsync(inventoryRow);
        TempData["Success"]="Verified shelf quantity saved and shelf alerts were checked.";return RedirectToAction(nameof(Index));
    }

    private IQueryable<ApplicationUser> BranchEmployees()
    {
        var branchId=branch.UserBranchId??-1;
        var employeeRoleId=db.Roles.Where(r=>r.Name==AppRoles.Employee).Select(r=>r.Id);
        return users.Users.Where(u=>u.BranchId==branchId&&db.UserRoles.Any(ur=>ur.UserId==u.Id&&employeeRoleId.Contains(ur.RoleId))&&(u.LockoutEnd==null||u.LockoutEnd<=DateTimeOffset.UtcNow));
    }

    private async Task FillReceiveAsync()
    {
        ViewBag.Products=await db.Products.Where(p=>p.IsActive).OrderBy(p=>p.Name).ToListAsync();
        ViewBag.Employees=await BranchEmployees().OrderBy(u=>u.FullName).ToListAsync();
    }

    private async Task RefreshShelfAlertsForProductAsync(Inventory inventoryRow)
    {
        var product = inventoryRow.Product ?? await db.Products.Include(p=>p.Category).FirstOrDefaultAsync(p=>p.Id==inventoryRow.ProductId);
        if (product == null || !product.IsActive || !inventoryRow.QuantityOnShelf.HasValue) return;
        var thresholds = await db.ProductThresholds.ToListAsync();
        var threshold = thresholds.FirstOrDefault(x=>x.ProductId==product.Id)?.WarningQuantity
            ?? (product.CategoryId.HasValue ? thresholds.FirstOrDefault(x=>x.CategoryId==product.CategoryId.Value)?.WarningQuantity : null)
            ?? product.MinStockLevel;
        var shelf = inventoryRow.QuantityOnShelf.Value;
        var type = shelf == 0 ? "OUT_OF_SHELF" : shelf <= threshold ? "LOW_SHELF" : null;
        if (type == null) return;
        if (await db.Alerts.AnyAsync(a=>a.ProductId==product.Id && a.BranchId==inventoryRow.BranchId && a.AlertType==type && !a.IsResolved)) return;
        var recommendation = inventoryRow.QuantityInStock > 0
            ? "Stock exists in storage; restock the shelf from storage."
            : "Total stock is empty; receive new stock.";
        db.Alerts.Add(new Alert
        {
            BranchId = inventoryRow.BranchId,
            ProductId = product.Id,
            AlertType = type,
            Severity = type == "OUT_OF_SHELF" ? "CRITICAL" : "LOW",
            Message = $"{product.Name}: shelf quantity {shelf}; threshold {threshold}. {recommendation}",
            CreatedAt = DateTime.Now
        });
        await db.SaveChangesAsync();
        await audit.WriteAsync("AUTO_STOCK_ALERT","Alert",product.Id.ToString(),$"{type} created after shelf count.");
    }
}
