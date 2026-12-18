using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using RetailManagementSystem.Services;

namespace RetailManagementSystem.Controllers;

/// <summary>Manager of the online-store branch: sees the online orders of the branch and hands them to a delivery person.</summary>
[Authorize(Roles = AppRoles.Manager)]
public class OrdersController(RetailDbContext db, PosService pos, AuditService audit, BranchContext branch, UserManager<ApplicationUser> users) : Controller
{
    public async Task<IActionResult> Index()
    {
        var scope = branch.ScopeBranchId;
        var branchId = branch.UserBranchId ?? -1;
        var deliveryRoleIds = db.Roles.Where(r => r.Name == AppRoles.Delivery).Select(r => r.Id);
        ViewBag.DeliveryStaff = await users.Users
            .Where(u => u.BranchId == branchId && db.UserRoles.Any(ur => ur.UserId == u.Id && deliveryRoleIds.Contains(ur.RoleId)) && (u.LockoutEnd == null || u.LockoutEnd <= DateTimeOffset.UtcNow))
            .OrderBy(u => u.FullName).ToListAsync();
        ViewBag.IsOnlineBranch = await db.Branches.AnyAsync(b => b.Id == branchId && b.IsMainStore);
        var orders = await db.Sales.Include(s => s.Items).ThenInclude(i => i.Product)
            .Where(s => s.BranchId == scope && s.Source == "ONLINE").OrderByDescending(s => s.SaleDate).Take(100).ToListAsync();
        var driverIds = orders.Where(o => o.DeliveryUserId.HasValue).Select(o => o.DeliveryUserId!.Value).Distinct().ToList();
        ViewBag.DriverNames = await users.Users.Where(u => driverIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);
        return View(orders);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(int id, int deliveryUserId)
    {
        var scope = branch.ScopeBranchId;
        var order = await db.Sales.FirstOrDefaultAsync(s => s.Id == id && s.BranchId == scope && s.Source == "ONLINE");
        if (order == null) return NotFound();
        if (order.DeliveryStatus != "PENDING") { TempData["Error"] = "Only orders that have not left yet can be (re)assigned."; return RedirectToAction(nameof(Index)); }
        var driver = await users.FindByIdAsync(deliveryUserId.ToString());
        if (driver == null || driver.BranchId != branch.UserBranchId || !await users.IsInRoleAsync(driver, AppRoles.Delivery))
        { TempData["Error"] = "Choose a delivery person from your branch."; return RedirectToAction(nameof(Index)); }
        order.DeliveryUserId = driver.Id;
        await db.SaveChangesAsync();
        await audit.WriteAsync("ASSIGN_DELIVERY", "Sale", id.ToString(), $"To {driver.UserName}");
        TempData["Success"] = $"Order #{id} assigned to {driver.FullName}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var scope = branch.ScopeBranchId;
        if (!await db.Sales.AnyAsync(s => s.Id == id && s.BranchId == scope && s.Source == "ONLINE")) return NotFound();
        try { await pos.CancelOnlineOrderAsync(id, User.Identity?.Name ?? "Manager"); await audit.WriteAsync("CANCEL_ONLINE_ORDER", "Sale", id.ToString(), "By manager"); TempData["Success"] = "Order cancelled and stock restored."; }
        catch (Exception ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index));
    }
}
