using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Services;
using RetailManagementSystem.ViewModels;

namespace RetailManagementSystem.Controllers;
public class DashboardController(RetailDbContext db, BranchContext branch):Controller
{
    public async Task<IActionResult> Index()
    {
        // Only Admin and Manager have a dashboard; everyone else goes to their own home page.
        if (!User.IsInRole(AppRoles.Admin) && !User.IsInRole(AppRoles.Manager))
        {
            var (c, a) = Landing.For(User);
            return RedirectToAction(a, c);
        }

        var scope = branch.ScopeBranchId;            // Admin: null = all branches (or the branch picked in the top bar); Manager: own branch
        var today = DateTime.Today;
        var sales = db.Sales.Where(s => (scope == null || s.BranchId == scope) && s.PaymentStatus == "COMPLETED");

        // Stock status per (branch, active product). A catalog product the branch never received counts as out of stock.
        var branchIds = await db.Branches.Where(b => scope == null ? b.IsActive : b.Id == scope).Select(b => b.Id).ToListAsync();
        var products = await db.Products.Where(p => p.IsActive).Select(p => new { p.Id, p.Name, p.Sku, p.MinStockLevel }).ToListAsync();
        var stock = (await db.Inventory.Where(i => branchIds.Contains(i.BranchId)).Select(i => new { i.ProductId, i.BranchId, i.QuantityInStock }).ToListAsync())
            .ToDictionary(i => (i.ProductId, i.BranchId), i => i.QuantityInStock);

        var rows = (from b in branchIds from p in products
                    let q = stock.GetValueOrDefault((p.Id, b))
                    select new { p, Branch = b, Qty = q, State = StockState.Of(q, p.MinStockLevel) }).ToList();

        var vm = new DashboardVm
        {
            IsAllBranches = scope == null,
            ScopeName = scope == null ? "All branches" : (await db.Branches.Where(b => b.Id == scope).Select(b => b.Name).FirstOrDefaultAsync() ?? "Branch"),
            ProductTypes = rows.Where(r => r.Qty > 0).Select(r => r.p.Id).Distinct().Count(),
            InStock = rows.Count(r => r.State == StockState.InStock),
            LowStock = rows.Count(r => r.State == StockState.Low),
            OutOfStock = rows.Count(r => r.State == StockState.Out),
            OpenAlerts = await db.Alerts.CountAsync(a => !a.IsResolved && (scope == null || a.BranchId == scope)),
            TodaySales = await sales.Where(s => s.SaleDate >= today).SumAsync(s => (double?)s.TotalAmount) ?? 0,
            RecentSales = await sales.OrderByDescending(s => s.SaleDate).Take(8).ToListAsync()
        };

        // Products to review: worst first, one line per product (the branch with the least stock when viewing all branches).
        vm.ReviewRows = rows.Where(r => r.State != StockState.InStock)
            .GroupBy(r => r.p.Id).Select(g => g.OrderBy(r => r.Qty).First())
            .OrderBy(r => r.Qty).Take(8)
            .Select(r => new StockReviewRow { Name = r.p.Name, Sku = r.p.Sku, OnHand = r.Qty, Minimum = r.p.MinStockLevel, State = r.State })
            .ToList();

        // Sales of the last 7 days (one bar per day, zero-filled).
        var since7 = today.AddDays(-6);
        var daily = await sales.Where(s => s.SaleDate >= since7).GroupBy(s => s.SaleDate.Date)
            .Select(g => new { Day = g.Key, Total = g.Sum(s => s.TotalAmount) }).ToListAsync();
        for (var d = since7; d <= today; d = d.AddDays(1))
            vm.Last7Days.Add(new ChartPoint { Label = d.ToString("ddd dd"), Value = daily.FirstOrDefault(x => x.Day == d)?.Total ?? 0 });

        // Top selling products in the last 30 days.
        var since30 = today.AddDays(-29);
        vm.TopProducts = await db.SaleItems
            .Where(i => i.Sale != null && i.Sale.PaymentStatus == "COMPLETED" && i.Sale.SaleDate >= since30 && (scope == null || i.Sale.BranchId == scope))
            .GroupBy(i => i.Product!.Name)
            .Select(g => new ChartPoint { Label = g.Key, Value = g.Sum(i => i.Quantity) })
            .OrderByDescending(x => x.Value).Take(6).ToListAsync();

        // Slow movers: products sitting on the shelves (stock > 0) that sold the least in the last 30 days.
        var soldByProduct = await db.SaleItems
            .Where(i => i.Sale != null && i.Sale.PaymentStatus == "COMPLETED" && (scope == null || i.Sale.BranchId == scope))
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, Units30 = g.Sum(i => i.Sale!.SaleDate >= since30 ? i.Quantity : 0), LastSold = g.Max(i => (DateTime?)i.Sale!.SaleDate) })
            .ToDictionaryAsync(x => x.ProductId);
        vm.SlowMovers = rows.Where(r => r.Qty > 0).GroupBy(r => r.p.Id)
            .Select(g => { var s = soldByProduct.GetValueOrDefault(g.Key); return new SlowMoverRow { Name = g.First().p.Name, OnHand = g.Sum(r => r.Qty), UnitsSold = s?.Units30 ?? 0, LastSold = s?.LastSold }; })
            .OrderBy(x => x.UnitsSold).ThenByDescending(x => x.OnHand).Take(8).ToList();

        // Returns & profit (last 30 days). Cost uses the product's purchase price.
        var saleDays = await db.SaleItems
            .Where(i => i.Sale != null && i.Sale.PaymentStatus == "COMPLETED" && i.Sale.SaleDate >= since30 && (scope == null || i.Sale.BranchId == scope))
            .GroupBy(i => i.Sale!.SaleDate.Date)
            .Select(g => new { Day = g.Key, Revenue = g.Sum(i => i.Subtotal), Cost = g.Sum(i => i.Quantity * i.Product!.PurchasePrice) })
            .ToListAsync();
        var returnLines = from ri in db.SalesReturnItems
                          join p in db.Products on ri.ProductId equals p.Id
                          where ri.SalesReturn!.ReturnDate >= since30 && (scope == null || ri.SalesReturn.Sale!.BranchId == scope)
                          select new { Day = ri.SalesReturn!.ReturnDate.Date, p.Name, ri.Quantity, Refund = ri.Quantity * ri.UnitPrice, Cost = ri.Quantity * p.PurchasePrice };
        var returnDays = await returnLines.GroupBy(r => r.Day)
            .Select(g => new { Day = g.Key, Refund = g.Sum(r => r.Refund), Cost = g.Sum(r => r.Cost), Units = g.Sum(r => r.Quantity) })
            .ToListAsync();
        double ProfitOn(DateTime d) =>
            (saleDays.Where(x => x.Day == d).Sum(x => x.Revenue - x.Cost)) - (returnDays.Where(x => x.Day == d).Sum(x => x.Refund - x.Cost));

        var returns = db.SalesReturns.Where(r => scope == null || r.Sale!.BranchId == scope);
        var revenue30 = saleDays.Sum(x => x.Revenue);
        vm.Returns30 = returnDays.Sum(x => x.Refund);
        vm.ReturnedUnits30 = returnDays.Sum(x => x.Units);
        vm.Returns30Count = await returns.CountAsync(r => r.ReturnDate >= since30);
        vm.ReturnsToday = returnDays.Where(x => x.Day == today).Sum(x => x.Refund);
        vm.ReturnsTodayCount = await returns.CountAsync(r => r.ReturnDate >= today);
        vm.NetRevenue30 = revenue30 - vm.Returns30;
        vm.Profit30 = saleDays.Sum(x => x.Revenue - x.Cost) - returnDays.Sum(x => x.Refund - x.Cost);
        vm.Margin30 = vm.NetRevenue30 > 0 ? 100 * vm.Profit30 / vm.NetRevenue30 : 0;
        vm.ReturnRate30 = revenue30 > 0 ? 100 * vm.Returns30 / revenue30 : 0;
        vm.ProfitToday = ProfitOn(today);
        for (var d = since7; d <= today; d = d.AddDays(1))
            vm.ProfitLast7Days.Add(new ChartPoint { Label = d.ToString("ddd dd"), Value = ProfitOn(d) });
        vm.TopReturned = await returnLines.GroupBy(r => r.Name)
            .Select(g => new ChartPoint { Label = g.Key, Value = g.Sum(r => r.Quantity) })
            .OrderByDescending(x => x.Value).Take(6).ToListAsync();

        // Shelf Vision activity for this scope.
        var since30Shelf = DateTime.Now.AddDays(-30);
        var observations = db.ShelfObservations.Where(o => scope == null || o.BranchId == scope);
        vm.ShelfScans30Days = await observations.CountAsync(o => o.CapturedAt >= since30Shelf);
        vm.PendingDetections = await db.Detections.CountAsync(d => d.Status == "PENDING" && observations.Any(o => o.Id == d.ObservationId));

        // Admin, all branches: compare branches (last 7 days sales).
        if (User.IsInRole(AppRoles.Admin) && scope == null)
        {
            var perBranch = await db.Sales.Where(s => s.PaymentStatus == "COMPLETED" && s.SaleDate >= since7 && s.BranchId != null)
                .GroupBy(s => s.BranchId).Select(g => new { Id = g.Key, Total = g.Sum(s => s.TotalAmount) }).ToListAsync();
            vm.BranchSales = (await db.Branches.Where(b => b.IsActive).OrderBy(b => b.Name).Select(b => new { b.Id, b.Name }).ToListAsync())
                .Select(b => new ChartPoint { Label = b.Name, Value = perBranch.FirstOrDefault(x => x.Id == b.Id)?.Total ?? 0 })
                .OrderByDescending(x => x.Value).ToList();
        }
        return View(vm);
    }
}
