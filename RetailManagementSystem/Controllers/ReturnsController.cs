using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using RetailManagementSystem.Services;

namespace RetailManagementSystem.Controllers;
[Authorize(Roles=AppRoles.Cashier)]
public class ReturnsController(RetailDbContext db, AuditService audit, BranchContext branch, ProductSyncTrigger stockVisionSync) : Controller
{
    public async Task<IActionResult> Index()
    {
        var scope = branch.ScopeBranchId;
        ViewBag.RecentSales = await db.Sales.Include(x => x.Items).Where(x => x.PaymentStatus == "COMPLETED" && x.BranchId == scope && x.Source == "POS").OrderByDescending(x => x.SaleDate).Take(20).ToListAsync();
        return View(await db.SalesReturns.Include(x=>x.Sale).Include(x=>x.Items).Where(x=>x.Sale!.BranchId==scope).OrderByDescending(x=>x.ReturnDate).ToListAsync());
    }
    [HttpGet] public async Task<IActionResult> Create(int saleId) { var scope=branch.ScopeBranchId;var sale=await db.Sales.Include(x=>x.Items).ThenInclude(x=>x.Product).FirstOrDefaultAsync(x=>x.Id==saleId&&x.BranchId==scope);return sale==null?NotFound():View(sale); }
    [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Create(int saleId,int saleItemId,int quantity,bool restoreStock,string refundMethod) {
        if(quantity<=0||refundMethod is not ("CASH" or "CARD" or "STORE_CREDIT"))return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var scope=branch.ScopeBranchId;var sale=await db.Sales.Include(x=>x.Items).FirstOrDefaultAsync(x=>x.Id==saleId&&x.BranchId==scope);if(sale==null)return NotFound();
        if(sale.PaymentStatus!="COMPLETED")return BadRequest("Only completed sales can be returned.");
        var item=sale.Items.FirstOrDefault(x=>x.Id==saleItemId);if(item==null)return BadRequest("Sale item not found.");
        var already=await db.SalesReturnItems.Where(x=>x.SaleItemId==saleItemId).SumAsync(x=>(int?)x.Quantity)??0;
        if(quantity>item.Quantity-already)return BadRequest("Return quantity exceeds the quantity originally sold and not yet returned.");
        var refund=Math.Round(item.UnitPrice*quantity,2);var user=User.Identity?.Name??"Staff";
        var ret=new SalesReturn{SaleId=saleId,RefundAmount=refund,RefundMethod=refundMethod,ProcessedBy=user};
        ret.Items.Add(new SalesReturnItem{SaleItemId=saleItemId,ProductId=item.ProductId,Quantity=quantity,RestoreStock=restoreStock,UnitPrice=item.UnitPrice});db.SalesReturns.Add(ret);
        if(restoreStock){var inv=await db.Inventory.SingleOrDefaultAsync(x=>x.ProductId==item.ProductId&&x.BranchId==sale.BranchId);if(inv==null){inv=new Inventory{ProductId=item.ProductId,BranchId=sale.BranchId!.Value,QuantityInStock=0,UpdatedAt=DateTime.Now};db.Inventory.Add(inv);}inv.QuantityInStock=checked(inv.QuantityInStock+quantity);inv.UpdatedAt=DateTime.Now;db.StockMovements.Add(new StockMovement{ProductId=item.ProductId,BranchId=sale.BranchId,MovementType="RETURN",Quantity=quantity,Reference=$"RETURN-SALE-{saleId}",Employee=user,Reason="Customer return",CreatedAt=DateTime.Now});}
        await db.SaveChangesAsync();await tx.CommitAsync();if(restoreStock)stockVisionSync.RequestSync();await audit.WriteAsync("REFUND","SalesReturn",ret.Id.ToString(),$"Sale {saleId}; amount {refund}; stock restored {restoreStock}");return RedirectToAction(nameof(Index));
    }
}
