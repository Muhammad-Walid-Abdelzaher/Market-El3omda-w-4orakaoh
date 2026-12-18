using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Services;
using RetailManagementSystem.ViewModels;

namespace RetailManagementSystem.Controllers;
[Authorize(Roles=AppRoles.Cashier)]
public class PosController(RetailDbContext db,PosService pos,AuditService audit,BranchContext branch):Controller
{
    [HttpGet] public IActionResult Index()=>View(new PosVm{Cashier = User.Identity?.Name ?? "Cashier"});
    [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Checkout(PosVm vm){try{if(vm.Items==null)vm.Items=[];var id=await pos.CheckoutAsync(branch.RequireUserBranchId(),vm.Items.Select(x=>new CheckoutLine(x.ProductId,x.Quantity)),User.Identity?.Name??vm.Cashier,"CASH");await audit.WriteAsync("CHECKOUT", "Sale", id.ToString(), "Payment CASH");return RedirectToAction(nameof(Receipt),new{id});}catch(Exception ex){ModelState.AddModelError("",ex.Message);return View("Index",vm);}}
    public async Task<IActionResult> Receipt(int id){var scope=branch.ScopeBranchId;var sale=await db.Sales.Include(s=>s.Items).ThenInclude(i=>i.Product).FirstOrDefaultAsync(s=>s.Id==id&&s.BranchId==scope);return sale==null?NotFound():View(sale);}
}

