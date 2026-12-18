using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using RetailManagementSystem.ViewModels;
using RetailManagementSystem.Services;

namespace RetailManagementSystem.Controllers;

/// <summary>
/// Admin creates Managers (and assigns them a branch).
/// A Manager creates Employee / Cashier / Delivery accounts, always inside the manager's own branch.
/// </summary>
[Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
public class UsersController(UserManager<ApplicationUser> users, RoleManager<IdentityRole<int>> roles, RetailDbContext db, BranchContext branch, AuditService audit) : Controller
{
    private bool IsAdmin => User.IsInRole(AppRoles.Admin);

    private string[] CreatableRoles => IsAdmin ? new[] { AppRoles.Manager } : AppRoles.CreatableByManager;

    public async Task<IActionResult> Index()
    {
        var branchNames = await db.Branches.ToDictionaryAsync(b => b.Id, b => b.Name);
        var query = users.Users.AsQueryable();
        if (!IsAdmin) { var mine = branch.UserBranchId ?? -1; query = query.Where(u => u.BranchId == mine); }
        var data = await query.OrderBy(x => x.UserName).ToListAsync();
        var rows = new List<UserRowVm>();
        foreach (var u in data)
        {
            var r = (await users.GetRolesAsync(u)).ToList();
            if (r.Contains(AppRoles.Client)) continue;                      // clients are not staff
            if (!IsAdmin && (r.Contains(AppRoles.Admin) || r.Contains(AppRoles.Manager)) && u.UserName != User.Identity?.Name) continue;
            rows.Add(new UserRowVm { User = u, Roles = r, BranchName = u.BranchId.HasValue && branchNames.TryGetValue(u.BranchId.Value, out var n) ? n : null });
        }
        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await FillCreateViewBag();
        return View(new CreateUserVm { Role = CreatableRoles[0] });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateUserVm vm)
    {
        if (!CreatableRoles.Contains(vm.Role)) ModelState.AddModelError(nameof(vm.Role), "You are not allowed to create this type of account.");

        int? branchId;
        if (IsAdmin)
        {
            branchId = vm.BranchId;
            if (branchId == null || !await db.Branches.AnyAsync(b => b.Id == branchId && b.IsActive))
                ModelState.AddModelError(nameof(vm.BranchId), "Choose an active branch for the manager.");
        }
        else
        {
            branchId = branch.UserBranchId;                                    // never trust a posted branch
            if (branchId == null) ModelState.AddModelError("", "Your account is not assigned to a branch.");
        }

        if (!ModelState.IsValid) { await FillCreateViewBag(); return View(vm); }

        var user = new ApplicationUser { FullName = vm.FullName.Trim(), UserName = vm.UserName.Trim(), Email = vm.Email.Trim(), EmailConfirmed = true, BranchId = branchId };
        var result = await users.CreateAsync(user, vm.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
            await FillCreateViewBag(); return View(vm);
        }

        if (!await roles.RoleExistsAsync(vm.Role)) await roles.CreateAsync(new IdentityRole<int>(vm.Role));
        await users.AddToRoleAsync(user, vm.Role);
        await audit.WriteAsync("CREATE_USER", "ApplicationUser", user.Id.ToString(), $"Role {vm.Role}; branch {branchId}");
        TempData["Success"] = $"Account created with the {vm.Role} role.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLock(int id)
    {
        var user = await users.FindByIdAsync(id.ToString());
        if (user == null) return NotFound();

        var targetRoles = await users.GetRolesAsync(user);
        if (targetRoles.Contains(AppRoles.Admin))
        {
            TempData["Error"] = "The admin account cannot be locked.";
            return RedirectToAction(nameof(Index));
        }
        if (!IsAdmin)
        {
            // A manager may only lock/unlock staff of their own branch.
            var ok = user.BranchId == branch.UserBranchId && targetRoles.Any(r => AppRoles.CreatableByManager.Contains(r));
            if (!ok) return Forbid();
        }

        user.LockoutEnabled = true;
        user.LockoutEnd = user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow ? null : DateTimeOffset.UtcNow.AddYears(50);
        await users.UpdateAsync(user);
        await audit.WriteAsync("TOGGLE_USER_LOCK", "ApplicationUser", id.ToString());
        TempData["Success"] = "Account status updated.";
        return RedirectToAction(nameof(Index));
    }

    private async Task FillCreateViewBag()
    {
        ViewBag.Roles = CreatableRoles;
        ViewBag.IsAdmin = IsAdmin;
        ViewBag.Branches = IsAdmin ? await db.Branches.Where(b => b.IsActive).OrderBy(b => b.Name).ToListAsync() : new List<Branch>();
    }
}
