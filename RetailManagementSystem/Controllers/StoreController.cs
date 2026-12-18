using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using RetailManagementSystem.Services;
using RetailManagementSystem.ViewModels;

namespace RetailManagementSystem.Controllers;

/// <summary>
/// The client-facing online store. Clients see the products of the branch the admin marked as the online store
/// and order from that branch's stock. Visa is paid online at checkout (simulated gateway); cash is collected by the delivery person.
/// </summary>
public class StoreController(RetailDbContext db, PosService pos, AuditService audit, UserManager<ApplicationUser> users, FakePaymentGateway gateway) : Controller
{
    private const string CartKey = "cart";

    private Task<Branch?> MainStoreAsync() => db.Branches.FirstOrDefaultAsync(b => b.IsMainStore && b.IsActive);

    private Dictionary<int, int> GetCart() =>
        HttpContext.Session.GetString(CartKey) is { Length: > 0 } json
            ? (JsonSerializer.Deserialize<Dictionary<int, int>>(json) ?? new()) : new();

    private void SaveCart(Dictionary<int, int> cart) => HttpContext.Session.SetString(CartKey, JsonSerializer.Serialize(cart));

    // ---- browse (public) -------------------------------------------------
    [AllowAnonymous]
    public async Task<IActionResult> Index(string? q, int? categoryId)
    {
        var store = await MainStoreAsync();
        var vm = new StoreIndexVm { Query = q, CategoryId = categoryId, StoreAvailable = store != null, BranchName = store?.Name ?? "" };
        vm.Categories = await db.Categories.OrderBy(c => c.Name).ToListAsync();
        if (store == null) return View(vm);

        var query = db.Inventory.Include(i => i.Product).Where(i => i.BranchId == store.Id && i.Product != null && i.Product.IsActive);
        if (categoryId.HasValue) query = query.Where(i => i.Product!.CategoryId == categoryId);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(i => i.Product!.Name.Contains(q) || (i.Product.Brand != null && i.Product.Brand.Contains(q)));
        vm.Products = (await query.OrderBy(i => i.Product!.Name).ToListAsync())
            .Select(i => new StoreProductVm { Product = i.Product!, Available = i.QuantityInStock }).ToList();
        return View(vm);
    }

    // ---- cart (clients only) ---------------------------------------------
    [Authorize(Roles = AppRoles.Client)]
    public async Task<IActionResult> Cart() => View(await BuildCartAsync());

    [Authorize(Roles = AppRoles.Client), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddToCart(int productId, int quantity = 1, string? returnUrl = null)
    {
        var store = await MainStoreAsync();
        if (store == null) { TempData["Error"] = "The online store is not available right now."; return RedirectToAction(nameof(Index)); }
        var available = await db.Inventory.Where(i => i.BranchId == store.Id && i.ProductId == productId && i.Product!.IsActive).Select(i => (int?)i.QuantityInStock).FirstOrDefaultAsync();
        if (available == null) return NotFound();
        var cart = GetCart();
        var wanted = (cart.TryGetValue(productId, out var current) ? current : 0) + Math.Max(1, quantity);
        if (wanted > available) { TempData["Error"] = $"Only {available} left in stock."; wanted = Math.Min(wanted, available.Value); }
        if (wanted <= 0) { cart.Remove(productId); } else cart[productId] = wanted;
        SaveCart(cart);
        if (TempData["Error"] == null) TempData["Success"] = "Added to your cart.";
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = AppRoles.Client), HttpPost, ValidateAntiForgeryToken]
    public IActionResult UpdateCart(int productId, int quantity)
    {
        var cart = GetCart();
        if (quantity <= 0) cart.Remove(productId); else if (cart.ContainsKey(productId)) cart[productId] = quantity;
        SaveCart(cart);
        return RedirectToAction(nameof(Cart));
    }

    // ---- checkout --------------------------------------------------------
    [Authorize(Roles = AppRoles.Client), HttpGet]
    public async Task<IActionResult> Checkout()
    {
        var cart = await BuildCartAsync();
        if (!cart.Lines.Any()) { TempData["Error"] = "Your cart is empty."; return RedirectToAction(nameof(Index)); }
        var me = await users.GetUserAsync(User);
        ViewBag.Cart = cart;
        return View(new CheckoutVm { CustomerName = me?.FullName ?? "", Phone = me?.PhoneNumber ?? "", Address = me?.Address ?? "" });
    }

    [Authorize(Roles = AppRoles.Client), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(CheckoutVm vm)
    {
        var store = await MainStoreAsync();
        var cart = await BuildCartAsync();
        if (store == null || !cart.Lines.Any()) { TempData["Error"] = "Your cart is empty or the store is unavailable."; return RedirectToAction(nameof(Index)); }
        if (vm.PaymentMethod is not ("CASH" or "CARD")) ModelState.AddModelError(nameof(vm.PaymentMethod), "Choose cash on delivery or pay by visa now.");
        if (!ModelState.IsValid) { ViewBag.Cart = cart; return View(ClearCard(vm)); }
        var me = await users.GetUserAsync(User);
        if (me == null) return Forbid();

        // Visa is paid now, before the order is created (simulated gateway). Cash is collected by the delivery person.
        PaymentResult? payment = null;
        if (vm.PaymentMethod == "CARD")
        {
            if (!TryParseExpiry(vm.CardExpiry, out var month, out var year))
            { ModelState.AddModelError(nameof(vm.CardExpiry), "Enter the expiry date as MM/YY."); ViewBag.Cart = cart; return View(ClearCard(vm)); }
            payment = gateway.Charge(new CardDetails(vm.CardNumber ?? "", vm.CardHolder ?? "", month, year, vm.CardCvv ?? ""), cart.Total);
            if (!payment.Approved)
            {
                await audit.WriteAsync("PAYMENT_DECLINED", "Sale", null, $"Visa{(payment.Last4 != null ? " ****" + payment.Last4 : "")}: {payment.Message}");
                ModelState.AddModelError("", "Payment failed: " + payment.Message);
                ViewBag.Cart = cart; return View(ClearCard(vm));
            }
        }

        try
        {
            var id = await pos.PlaceOnlineOrderAsync(store.Id, cart.Lines.Select(l => new CheckoutLine(l.Product.Id, l.Quantity)),
                new OnlineOrderInfo(me.Id, vm.CustomerName.Trim(), vm.Phone, vm.Address, vm.PaymentMethod, payment?.Reference));
            SaveCart(new());
            await audit.WriteAsync("ONLINE_ORDER", "Sale", id.ToString(),
                payment != null ? $"Paid online by visa ****{payment.Last4}, ref {payment.Reference}" : "Cash on delivery");
            TempData["Success"] = payment != null
                ? $"Payment approved (ref {payment.Reference}). Order #{id} is paid and will be delivered soon."
                : $"Order #{id} placed. You will pay cash when it arrives.";
            return RedirectToAction(nameof(Orders));
        }
        catch (Exception ex)
        {
            // The order could not be created (e.g. stock ran out): give the money back.
            if (payment?.Reference != null) { gateway.Refund(payment.Reference); await audit.WriteAsync("PAYMENT_REFUNDED", "Sale", null, $"ref {payment.Reference}: order failed"); }
            ModelState.AddModelError("", (payment != null ? "Your payment was refunded. " : "") + ex.GetBaseException().Message);
            ViewBag.Cart = cart; return View(ClearCard(vm));
        }
    }

    /// <summary>Card data is never sent back to the browser.</summary>
    private CheckoutVm ClearCard(CheckoutVm vm)
    {
        foreach (var k in new[] { nameof(vm.CardNumber), nameof(vm.CardCvv), nameof(vm.CardExpiry) }) ModelState.Remove(k);
        vm.CardNumber = null; vm.CardCvv = null; vm.CardExpiry = null;
        return vm;
    }

    private static bool TryParseExpiry(string? text, out int month, out int year)
    {
        month = year = 0;
        var parts = (text ?? "").Split('/', StringSplitOptions.TrimEntries);
        return parts.Length == 2 && int.TryParse(parts[0], out month) && int.TryParse(parts[1], out year);
    }

    // ---- my orders -------------------------------------------------------
    [Authorize(Roles = AppRoles.Client)]
    public async Task<IActionResult> Orders()
    {
        var me = await users.GetUserAsync(User);
        var myId = me?.Id ?? -1;
        return View(await db.Sales.Include(s => s.Items).ThenInclude(i => i.Product)
            .Where(s => s.CustomerId == myId && s.Source == "ONLINE").OrderByDescending(s => s.SaleDate).ToListAsync());
    }

    [Authorize(Roles = AppRoles.Client), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelOrder(int id)
    {
        var me = await users.GetUserAsync(User);
        var order = await db.Sales.FirstOrDefaultAsync(s => s.Id == id && s.CustomerId == me!.Id && s.Source == "ONLINE");
        if (order == null) return NotFound();
        if (order.DeliveryStatus != "PENDING") { TempData["Error"] = "This order is already on its way and can no longer be cancelled."; return RedirectToAction(nameof(Orders)); }
        try { await pos.CancelOnlineOrderAsync(id, me!.FullName); await audit.WriteAsync("CANCEL_ONLINE_ORDER", "Sale", id.ToString()); TempData["Success"] = "Order cancelled."; }
        catch (Exception ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Orders));
    }

    private async Task<CartVm> BuildCartAsync()
    {
        var store = await MainStoreAsync();
        var cart = GetCart();
        var vm = new CartVm { BranchName = store?.Name ?? "" };
        if (store == null || cart.Count == 0) return vm;
        var ids = cart.Keys.ToList();
        var rows = await db.Inventory.Include(i => i.Product).Where(i => i.BranchId == store.Id && ids.Contains(i.ProductId) && i.Product!.IsActive).ToListAsync();
        foreach (var r in rows)
            vm.Lines.Add(new CartLineVm { Product = r.Product!, Available = r.QuantityInStock, Quantity = Math.Min(cart[r.ProductId], Math.Max(r.QuantityInStock, 1)) });
        return vm;
    }
}
