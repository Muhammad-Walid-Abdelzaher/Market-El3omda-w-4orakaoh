using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using RetailManagementSystem.Services;

namespace RetailManagementSystem.Controllers;

[Authorize(Roles=AppRoles.Manager)]
public class CategoriesController(RetailDbContext db, AuditService audit) : Controller
{
    public async Task<IActionResult> Index()
    {
        var categories = await db.Categories
            .Include(c => c.Products)
            .OrderBy(c => c.Name)
            .ToListAsync();

        return View(categories);
    }

    [HttpGet]
    public IActionResult Create() => View("Form", new Category());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Category model)
    {
        model.Name = model.Name.Trim();

        if (await db.Categories.AnyAsync(c => c.Name == model.Name))
            ModelState.AddModelError(nameof(model.Name), "A category with this name already exists.");

        if (!ModelState.IsValid)
            return View("Form", model);

        model.CreatedAt = DateTime.Now;
        db.Categories.Add(model);
        await db.SaveChangesAsync();
        await audit.WriteAsync("CREATE", "Category", model.Id.ToString(), model.Name);

        TempData["Success"] = "Category created successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var category = await db.Categories.FindAsync(id);
        return category is null ? NotFound() : View("Form", category);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Category model)
    {
        if (id != model.Id)
            return BadRequest();

        model.Name = model.Name.Trim();

        if (await db.Categories.AnyAsync(c => c.Id != id && c.Name == model.Name))
            ModelState.AddModelError(nameof(model.Name), "A category with this name already exists.");

        if (!ModelState.IsValid)
            return View("Form", model);

        var category = await db.Categories.FindAsync(id);
        if (category is null)
            return NotFound();

        category.Name = model.Name;
        category.Description = model.Description;
        await db.SaveChangesAsync();
        await audit.WriteAsync("UPDATE", "Category", id.ToString(), category.Name);

        TempData["Success"] = "Category updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var category = await db.Categories
            .Include(c => c.Products)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (category is null)
            return NotFound();

        if (category.Products.Count > 0)
        {
            TempData["Error"] = "This category cannot be deleted because products are assigned to it.";
            return RedirectToAction(nameof(Index));
        }

        db.Categories.Remove(category);
        await db.SaveChangesAsync();
        await audit.WriteAsync("DELETE", "Category", id.ToString());

        TempData["Success"] = "Category deleted successfully.";
        return RedirectToAction(nameof(Index));
    }
}
