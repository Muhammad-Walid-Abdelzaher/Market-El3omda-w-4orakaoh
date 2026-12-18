using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using RetailManagementSystem.Services;
namespace RetailManagementSystem.Controllers;
[Authorize(Roles=AppRoles.Manager)]
public class ThresholdsController(RetailDbContext db,AuditService audit):Controller
{
 public async Task<IActionResult> Index(){ViewBag.Products=await db.Products.Where(x=>x.IsActive).OrderBy(x=>x.Name).ToListAsync();ViewBag.Categories=await db.Categories.OrderBy(x=>x.Name).ToListAsync();return View(await db.ProductThresholds.ToListAsync());}
 [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Save(int? productId,int? categoryId,int warningQuantity){if(warningQuantity<0||(productId.HasValue==categoryId.HasValue))return BadRequest();var row=await db.ProductThresholds.FirstOrDefaultAsync(x=>x.ProductId==productId&&x.CategoryId==categoryId);if(row==null){row=new ProductThreshold{ProductId=productId,CategoryId=categoryId};db.ProductThresholds.Add(row);}row.WarningQuantity=warningQuantity;row.UpdatedAt=DateTime.Now;await db.SaveChangesAsync();await audit.WriteAsync("SAVE_THRESHOLD","ProductThreshold",row.Id.ToString(),$"Warning quantity {warningQuantity}");TempData["Success"]="Threshold saved.";return RedirectToAction(nameof(Index));}
 [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Delete(int id){var x=await db.ProductThresholds.FindAsync(id);if(x!=null){db.Remove(x);await db.SaveChangesAsync();await audit.WriteAsync("DELETE_THRESHOLD","ProductThreshold",id.ToString());}return RedirectToAction(nameof(Index));}
}
