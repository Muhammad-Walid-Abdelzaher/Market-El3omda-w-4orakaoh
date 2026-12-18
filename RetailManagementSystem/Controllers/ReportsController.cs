using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Services;
using RetailManagementSystem.ViewModels;

namespace RetailManagementSystem.Controllers;
/// <summary>Admin: all branches (or the branch picked in the top bar). Manager: own branch only.</summary>
[Authorize(Roles=AppRoles.Admin+","+AppRoles.Manager)]
public class ReportsController(RetailDbContext db,BranchContext branch):Controller
{
    public async Task<IActionResult> Sales(DateTime? from,DateTime? to,string? cashier){var scope=branch.ScopeBranchId;var q=db.Sales.Include(s=>s.Items).ThenInclude(i=>i.Product).Where(s=>(scope==null||s.BranchId==scope)&&s.PaymentStatus=="COMPLETED");ViewBag.BranchNames=await db.Branches.ToDictionaryAsync(b=>b.Id,b=>b.Name);if(from.HasValue)q=q.Where(s=>s.SaleDate>=from.Value.Date);if(to.HasValue)q=q.Where(s=>s.SaleDate<to.Value.Date.AddDays(1));if(!string.IsNullOrWhiteSpace(cashier))q=q.Where(s=>s.CashierName!=null&&s.CashierName.Contains(cashier));var sales=await q.OrderByDescending(s=>s.SaleDate).ToListAsync();ViewBag.From=from?.ToString("yyyy-MM-dd");ViewBag.To=to?.ToString("yyyy-MM-dd");ViewBag.Cashier=cashier;ViewBag.Total=sales.Sum(s=>s.TotalAmount);return View(sales);}
    public async Task<IActionResult> ExportSales(DateTime? from,DateTime? to,string? cashier){var scope=branch.ScopeBranchId;var q=db.Sales.Where(s=>scope==null||s.BranchId==scope);if(from.HasValue)q=q.Where(s=>s.SaleDate>=from.Value.Date);if(to.HasValue)q=q.Where(s=>s.SaleDate<to.Value.Date.AddDays(1));if(!string.IsNullOrWhiteSpace(cashier))q=q.Where(s=>s.CashierName!=null&&s.CashierName.Contains(cashier));var rows=await q.OrderBy(s=>s.SaleDate).ToListAsync();var csv="Receipt,Date,Cashier,Payment,Status,Total\r\n"+string.Join("\r\n",rows.Select(s=>$"{s.Id},\"{s.SaleDate:yyyy-MM-dd HH:mm:ss}\",\"{(s.CashierName??"").Replace("\"","\"\"")}\",{s.PaymentMethod},{s.PaymentStatus},{s.TotalAmount.ToString(System.Globalization.CultureInfo.InvariantCulture)}"));return File(System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv)).ToArray(),"text/csv","sales-report.csv");}
    public async Task<IActionResult> Inventory(string? status)
    {
        var rows=await InventoryRowsAsync();
        ViewBag.Status=status;
        ViewBag.Counts=rows.GroupBy(r=>r.State).ToDictionary(g=>g.Key,g=>g.Count());
        if(!string.IsNullOrWhiteSpace(status)) rows=rows.Where(r=>r.State==status).ToList();
        return View(rows);
    }
    public async Task<IActionResult> ExportInventory(){var rows=await InventoryRowsAsync();var csv="Branch,Product,Barcode,Total stock,Shelf quantity,Minimum stock,Status\r\n"+string.Join("\r\n",rows.Select(i=>$"\"{i.BranchName.Replace("\"","\"\"")}\",\"{i.Product.Name.Replace("\"","\"\"")}\",{i.Product.Barcode},{i.QuantityInStock},{i.QuantityOnShelf},{i.Product.MinStockLevel},{i.State}"));return File(System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv)).ToArray(),"text/csv","inventory-report.csv");}

    /// <summary>Every active product for every branch in scope; a product the branch never received shows as out of stock.</summary>
    private async Task<List<InventoryReportRow>> InventoryRowsAsync()
    {
        var scope=branch.ScopeBranchId;
        var branches=await db.Branches.Where(b=>scope==null?b.IsActive:b.Id==scope).OrderBy(b=>b.Name).ToListAsync();
        var ids=branches.Select(b=>b.Id).ToList();
        var products=await db.Products.Where(p=>p.IsActive).OrderBy(p=>p.Name).ToListAsync();
        var stock=await db.Inventory.Where(i=>ids.Contains(i.BranchId)).ToDictionaryAsync(i=>(i.ProductId,i.BranchId));
        return (from b in branches from p in products
                let row=stock.GetValueOrDefault((p.Id,b.Id))
                let q=row?.QuantityInStock??0
                select new InventoryReportRow{BranchName=b.Name,Product=p,QuantityInStock=q,QuantityOnShelf=row?.QuantityOnShelf,State=StockState.Of(q,p.MinStockLevel)}).ToList();
    }
}
