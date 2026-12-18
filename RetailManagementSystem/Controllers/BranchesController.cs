using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using RetailManagementSystem.Services;

namespace RetailManagementSystem.Controllers;

[Authorize(Roles = AppRoles.Admin)]
public class BranchesController(RetailDbContext db, AuditService audit, ProductSyncTrigger syncTrigger) : Controller
{
    public async Task<IActionResult> Index() => View(await db.Branches.OrderByDescending(b => b.IsMainStore).ThenBy(b => b.Name).ToListAsync());

    [HttpGet] public IActionResult Create() => View("Form", new Branch());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Branch model)
    {
        model.Name = (model.Name ?? "").Trim();
        if (await db.Branches.AnyAsync(b => b.Name == model.Name)) ModelState.AddModelError(nameof(model.Name), "A branch with this name already exists.");
        if (!ModelState.IsValid) return View("Form", model);
        var first = !await db.Branches.AnyAsync();
        db.Branches.Add(new Branch { Name = model.Name, Address = model.Address?.Trim(), Phone = model.Phone?.Trim(), IsActive = true, IsMainStore = first, CreatedAt = DateTime.Now });
        await db.SaveChangesAsync();
        await audit.WriteAsync("CREATE", "Branch", null, model.Name);
        syncTrigger.RequestSync();
        TempData["Success"] = "Branch created. Create its manager from the Accounts page.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet] public async Task<IActionResult> Edit(int id) { var b = await db.Branches.FindAsync(id); return b == null ? NotFound() : View("Form", b); }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Branch model)
    {
        var b = await db.Branches.FindAsync(id); if (b == null) return NotFound();
        model.Name = (model.Name ?? "").Trim();
        if (await db.Branches.AnyAsync(x => x.Id != id && x.Name == model.Name)) ModelState.AddModelError(nameof(model.Name), "A branch with this name already exists.");
        if (!ModelState.IsValid) return View("Form", model);
        if (!model.IsActive && b.IsMainStore) { TempData["Error"] = "The online store branch cannot be deactivated. Pick another online store first."; return RedirectToAction(nameof(Index)); }
        b.Name = model.Name; b.Address = model.Address?.Trim(); b.Phone = model.Phone?.Trim(); b.IsActive = model.IsActive;
        await db.SaveChangesAsync();
        await audit.WriteAsync("UPDATE", "Branch", id.ToString(), b.Name);
        syncTrigger.RequestSync();
        TempData["Success"] = "Branch updated.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>The products clients see on the website are the products of this branch.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetMainStore(int id)
    {
        var target = await db.Branches.FindAsync(id); if (target == null) return NotFound();
        if (!target.IsActive) { TempData["Error"] = "An inactive branch cannot be the online store."; return RedirectToAction(nameof(Index)); }
        await using var tx = await db.Database.BeginTransactionAsync();
        foreach (var b in await db.Branches.Where(b => b.IsMainStore && b.Id != id).ToListAsync()) b.IsMainStore = false;
        await db.SaveChangesAsync();                       // clear first: the DB allows only one main store
        target.IsMainStore = true;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        await audit.WriteAsync("SET_MAIN_STORE", "Branch", id.ToString(), target.Name);
        syncTrigger.RequestSync();
        TempData["Success"] = $"{target.Name} is now the online store shown to clients.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Admin picks which branch the dashboard/reports show (or all branches).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Scope(int id, string? returnUrl)
    {
        Response.Cookies.Append(BranchContext.AdminScopeCookie, id > 0 ? id.ToString() : "",
            new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, IsEssential = true, Expires = DateTimeOffset.UtcNow.AddDays(30) });
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction("Index", "Dashboard");
    }
}
