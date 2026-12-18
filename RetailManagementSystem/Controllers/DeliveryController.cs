using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using RetailManagementSystem.Services;

namespace RetailManagementSystem.Controllers;

/// <summary>The delivery person only sees and updates the online orders assigned to them.</summary>
[Authorize(Roles = AppRoles.Delivery)]
public class DeliveryController(RetailDbContext db, PosService pos, AuditService audit, UserManager<ApplicationUser> users) : Controller
{
    public async Task<IActionResult> Index()
    {
        var me = await users.GetUserAsync(User);
        var myId = me?.Id ?? -1;
        ViewBag.Done = await db.Sales.Where(s => s.DeliveryUserId == myId && s.Source == "ONLINE" && (s.DeliveryStatus == "DELIVERED" || s.DeliveryStatus == "CANCELLED"))
            .OrderByDescending(s => s.SaleDate).Take(15).ToListAsync();
        return View(await db.Sales.Include(s => s.Items).ThenInclude(i => i.Product)
            .Where(s => s.DeliveryUserId == myId && s.Source == "ONLINE" && (s.DeliveryStatus == "PENDING" || s.DeliveryStatus == "OUT_FOR_DELIVERY"))
            .OrderBy(s => s.SaleDate).ToListAsync());
    }

    private async Task<Sale?> MyOrderAsync(int id)
    {
        var me = await users.GetUserAsync(User);
        return await db.Sales.FirstOrDefaultAsync(s => s.Id == id && s.DeliveryUserId == me!.Id && s.Source == "ONLINE");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(int id)
    {
        var o = await MyOrderAsync(id); if (o == null) return NotFound();
        if (o.DeliveryStatus != "PENDING") { TempData["Error"] = "This order cannot be started."; return RedirectToAction(nameof(Index)); }
        o.DeliveryStatus = "OUT_FOR_DELIVERY"; await db.SaveChangesAsync();
        await audit.WriteAsync("DELIVERY_STARTED", "Sale", id.ToString());
        TempData["Success"] = $"Order #{id} is out for delivery.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Cash is collected at the door; visa orders were already paid online. The sale becomes COMPLETED only now.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delivered(int id)
    {
        var o = await MyOrderAsync(id); if (o == null) return NotFound();
        if (o.DeliveryStatus != "OUT_FOR_DELIVERY") { TempData["Error"] = "Start the delivery first."; return RedirectToAction(nameof(Index)); }
        var prepaid = o.PaymentStatus == "PAID";
        o.DeliveryStatus = "DELIVERED"; o.DeliveredAt = DateTime.Now; o.PaymentStatus = "COMPLETED";
        await db.SaveChangesAsync();
        await audit.WriteAsync("DELIVERED", "Sale", id.ToString(), prepaid ? "Paid online by visa" : $"Collected {o.TotalAmount:N2} cash");
        TempData["Success"] = prepaid
            ? $"Order #{id} delivered. Already paid online by visa — nothing to collect."
            : $"Order #{id} delivered. Collect {o.TotalAmount:N2} EGP cash.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Customer unreachable / refused: order is cancelled and the stock returns to the branch.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Failed(int id)
    {
        var o = await MyOrderAsync(id); if (o == null) return NotFound();
        try { await pos.CancelOnlineOrderAsync(id, User.Identity?.Name ?? "Delivery"); await audit.WriteAsync("DELIVERY_FAILED", "Sale", id.ToString()); TempData["Success"] = "Order marked as not delivered; stock was returned to the branch."; }
        catch (Exception ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index));
    }
}
