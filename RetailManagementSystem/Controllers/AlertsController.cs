using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using RetailManagementSystem.Services;

namespace RetailManagementSystem.Controllers;
[Authorize(Roles=AppRoles.Manager)]
public class AlertsController(RetailDbContext db, AuditService audit, BranchContext branch):Controller
{
    public async Task<IActionResult> Index(bool resolved=false){var scope=branch.ScopeBranchId;ViewBag.Resolved=resolved;return View(await db.Alerts.Where(a=>a.IsResolved==resolved&&a.BranchId==scope).OrderByDescending(a=>a.CreatedAt).ToListAsync());}

    [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> RefreshFromStock()
    {
        var branchId=branch.RequireUserBranchId();
        var rows=await db.Inventory.Include(i=>i.Product).ThenInclude(p=>p!.Category).Where(i=>i.BranchId==branchId&&i.Product!=null&&i.Product.IsActive).ToListAsync();
        var thresholds=await db.ProductThresholds.ToListAsync();int created=0;
        foreach(var inv in rows)
        {
            var p=inv.Product!;
            var shelf=inv.QuantityOnShelf;if(!shelf.HasValue)continue; // no verified shelf count: do not infer from total stock or AI output
            var threshold=thresholds.FirstOrDefault(x=>x.ProductId==p.Id)?.WarningQuantity ?? (p.CategoryId.HasValue ? thresholds.FirstOrDefault(x=>x.CategoryId==p.CategoryId.Value)?.WarningQuantity : null) ?? p.MinStockLevel;
            var type=shelf.Value==0?"OUT_OF_SHELF":shelf.Value<=threshold?"LOW_SHELF":null;if(type==null)continue;
            if(await db.Alerts.AnyAsync(a=>a.ProductId==p.Id&&a.BranchId==branchId&&a.AlertType==type&&!a.IsResolved))continue;
            var recommendation=inv.QuantityInStock>0?"Stock exists in storage; restock the shelf from storage.":"Total stock is empty; receive new stock.";
            db.Alerts.Add(new Alert{BranchId=branchId,ProductId=p.Id,AlertType=type,Severity=type=="OUT_OF_SHELF"?"CRITICAL":"LOW",Message=$"{p.Name}: shelf quantity {shelf.Value}; threshold {threshold}. {recommendation}",CreatedAt=DateTime.Now});created++;
        }
        await db.SaveChangesAsync();await audit.WriteAsync("REFRESH_STOCK_ALERTS","Alert",null,$"Branch {branchId}: created {created} alert(s) from recorded shelf quantities.");TempData["Success"]=$"Stock alert check completed. {created} new alert(s) created.";return RedirectToAction(nameof(Index));
    }
    [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Resolve(int id){var scope=branch.ScopeBranchId;var a=await db.Alerts.FirstOrDefaultAsync(x=>x.Id==id&&x.BranchId==scope);if(a==null)return NotFound();a.IsResolved=true;a.ResolvedAt=DateTime.Now;await db.SaveChangesAsync();await audit.WriteAsync("RESOLVE","Alert",id.ToString());TempData["Success"]="Alert resolved.";return RedirectToAction(nameof(Index));}
}
