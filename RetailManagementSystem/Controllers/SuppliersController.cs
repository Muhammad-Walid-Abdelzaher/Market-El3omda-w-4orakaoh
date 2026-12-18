using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using RetailManagementSystem.Services;

namespace RetailManagementSystem.Controllers;
[Authorize(Roles=AppRoles.Manager)]
public class SuppliersController(RetailDbContext db, AuditService audit) : Controller
{
    public async Task<IActionResult> Index() => View(await db.Suppliers.OrderBy(x=>x.Name).ToListAsync());
    [HttpGet] public IActionResult Create() => View("Form",new Supplier());
    [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Create(Supplier model) { if(!ModelState.IsValid)return View("Form",model); model.Name=model.Name.Trim(); db.Suppliers.Add(model); await db.SaveChangesAsync(); await audit.WriteAsync("CREATE","Supplier",model.Id.ToString(),model.Name); return RedirectToAction(nameof(Index)); }
    [HttpGet] public async Task<IActionResult> Edit(int id) { var x=await db.Suppliers.FindAsync(id); return x==null?NotFound():View("Form",x); }
    [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Edit(int id,Supplier model) { var x=await db.Suppliers.FindAsync(id); if(x==null)return NotFound(); if(!ModelState.IsValid)return View("Form",model); x.Name=model.Name.Trim();x.ContactName=model.ContactName;x.Phone=model.Phone;x.Email=model.Email;x.Address=model.Address;x.IsActive=model.IsActive;await db.SaveChangesAsync();await audit.WriteAsync("UPDATE","Supplier",id.ToString(),x.Name);return RedirectToAction(nameof(Index)); }
}
