using RetailManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;

namespace RetailManagementSystem.Controllers;
/// <summary>Manager creates and assigns restocking tasks to employees of the same branch. Employees execute them from "My tasks".</summary>
[Authorize(Roles=AppRoles.Manager)]
public class RestockingController(RetailDbContext db,AuditService audit,BranchContext branch,UserManager<ApplicationUser> users):Controller
{
    public async Task<IActionResult> Index()
    {
        var scope=branch.ScopeBranchId;
        ViewBag.Products=await db.Products.Where(p=>p.IsActive).OrderBy(p=>p.Name).ToListAsync();
        ViewBag.Employees=await BranchEmployeesAsync();
        return View(await db.RestockingTasks.Include(x=>x.Product).Where(t=>t.BranchId==scope).OrderByDescending(x=>x.CreatedAt).ToListAsync());
    }

    private async Task<List<ApplicationUser>> BranchEmployeesAsync()
    {
        var branchId=branch.UserBranchId??-1;
        var roleIds=db.Roles.Where(r=>r.Name==AppRoles.Employee).Select(r=>r.Id);
        return await users.Users.Where(u=>u.BranchId==branchId&&db.UserRoles.Any(ur=>ur.UserId==u.Id&&roleIds.Contains(ur.RoleId))).OrderBy(u=>u.FullName).ToListAsync();
    }

    [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Create(int productId,int quantity,string priority="MEDIUM",string? assignedTo=null)
    {
        var branchId=branch.RequireUserBranchId();
        if(quantity<=0||priority is not ("LOW" or "MEDIUM" or "HIGH" or "URGENT"))return BadRequest();
        var product=await db.Products.FirstOrDefaultAsync(x=>x.Id==productId&&x.IsActive);if(product==null)return NotFound();
        if(!string.IsNullOrWhiteSpace(assignedTo)&&!(await BranchEmployeesAsync()).Any(u=>u.UserName==assignedTo)) return BadRequest("Choose an employee from your branch.");
        var stock=await db.Inventory.Where(i=>i.ProductId==productId&&i.BranchId==branchId).Select(i=>(int?)i.QuantityInStock).FirstOrDefaultAsync()??0;
        var task=new RestockingTask{BranchId=branchId,ProductId=productId,QuantityNeeded=quantity,Priority=priority,Status="PENDING",Source="MANUAL",AssignedTo=string.IsNullOrWhiteSpace(assignedTo)?null:assignedTo,CreatedAt=DateTime.Now};
        db.RestockingTasks.Add(task);await db.SaveChangesAsync();
        await audit.WriteAsync("CREATE","RestockingTask",task.Id.ToString(),$"Product {productId}; quantity {quantity}; to {assignedTo}");
        TempData["Success"]=$"Restocking task created. Current recorded stock in this branch: {stock}.";return RedirectToAction(nameof(Index));
    }

    [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> UpdateStatus(int id,string status)
    {
        if(status is not ("IN_PROGRESS" or "COMPLETED" or "CANCELLED"))return BadRequest();
        var scope=branch.ScopeBranchId;var task=await db.RestockingTasks.FirstOrDefaultAsync(t=>t.Id==id&&t.BranchId==scope);if(task==null)return NotFound();
        task.Status=status;task.CompletedAt=status=="COMPLETED"?DateTime.Now:null;await db.SaveChangesAsync();
        await audit.WriteAsync("UPDATE_STATUS","RestockingTask",id.ToString(),status);TempData["Success"]="Restocking task updated.";return RedirectToAction(nameof(Index));
    }

    [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Delete(int id)
    {
        var scope=branch.ScopeBranchId;var task=await db.RestockingTasks.FirstOrDefaultAsync(t=>t.Id==id&&t.BranchId==scope);if(task==null)return NotFound();
        db.RestockingTasks.Remove(task);await db.SaveChangesAsync();await audit.WriteAsync("DELETE","RestockingTask",id.ToString(),$"Product {task.ProductId}");
        TempData["Success"]="Restocking task deleted.";return RedirectToAction(nameof(Index));
    }
}
