using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using RetailManagementSystem.Services;

namespace RetailManagementSystem.Controllers;

/// <summary>The employee's home: only the tasks the manager assigned to this employee.</summary>
[Authorize(Roles = AppRoles.Employee)]
public class TasksController(RetailDbContext db, InventoryService inventory, AuditService audit, BranchContext branch, UserManager<ApplicationUser> users) : Controller
{
    public async Task<IActionResult> Index()
    {
        var me = await users.GetUserAsync(User);
        if (me == null) return Forbid();
        var scope = branch.ScopeBranchId;
        ViewBag.Receiving = await db.ReceivingTasks.Include(t => t.Product)
            .Where(t => t.BranchId == scope && t.AssignedToUserId == me.Id && t.Status == "PENDING").OrderBy(t => t.CreatedAt).ToListAsync();
        ViewBag.History = await db.ReceivingTasks.Include(t => t.Product)
            .Where(t => t.BranchId == scope && t.AssignedToUserId == me.Id && t.Status != "PENDING").OrderByDescending(t => t.CreatedAt).Take(10).ToListAsync();
        var name = me.UserName;
        return View(await db.RestockingTasks.Include(t => t.Product)
            .Where(t => t.BranchId == scope && t.AssignedTo == name && (t.Status == "PENDING" || t.Status == "IN_PROGRESS"))
            .OrderByDescending(t => t.Priority == "URGENT").ThenByDescending(t => t.Priority == "HIGH").ThenBy(t => t.CreatedAt).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmReceive(int id)
    {
        var me = await users.GetUserAsync(User);
        if (me == null) return Forbid();
        try
        {
            await inventory.CompleteReceivingTaskAsync(id, me.Id, me.FullName);
            await audit.WriteAsync("RECEIVE", "ReceivingTask", id.ToString(), "Confirmed by employee");
            TempData["Success"] = "Stock received and added to the branch inventory.";
        }
        catch (Exception ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RestockStatus(int id, string status)
    {
        if (status is not ("IN_PROGRESS" or "COMPLETED")) return BadRequest();
        var scope = branch.ScopeBranchId;
        var name = User.Identity?.Name;
        // An employee can only touch tasks assigned to themselves in their own branch.
        var task = await db.RestockingTasks.FirstOrDefaultAsync(t => t.Id == id && t.BranchId == scope && t.AssignedTo == name);
        if (task == null) return NotFound();
        if (task.Status is "COMPLETED" or "CANCELLED") { TempData["Error"] = "This task is already closed."; return RedirectToAction(nameof(Index)); }
        task.Status = status; task.CompletedAt = status == "COMPLETED" ? DateTime.Now : null;
        await db.SaveChangesAsync();
        await audit.WriteAsync("UPDATE_STATUS", "RestockingTask", id.ToString(), status);
        TempData["Success"] = status == "COMPLETED" ? "Restocking task completed." : "Task started.";
        return RedirectToAction(nameof(Index));
    }
}
