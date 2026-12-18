using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using System.Data;

namespace RetailManagementSystem.Services;
public record CheckoutLine(int ProductId,int Quantity);
/// <summary>PaymentReference is set only for an online visa payment already approved at checkout.</summary>
public record OnlineOrderInfo(int CustomerId,string CustomerName,string Phone,string Address,string PaymentMethod,string? PaymentReference=null);

public class PosService(RetailDbContext db, ProductSyncTrigger stockVisionSync)
{
    /// <summary>In-store sale. Stock is taken from the cashier's own branch only.</summary>
    public Task<int> CheckoutAsync(int branchId,IEnumerable<CheckoutLine> lines,string cashier,string paymentMethod)
    {
        if(paymentMethod is not ("CASH" or "CARD")) throw new InvalidOperationException("Choose cash or card payment.");
        return CreateSaleAsync(branchId,lines,cashier,paymentMethod,online:null);
    }

    /// <summary>Online order from the client site. CASH is collected on delivery (PENDING until delivered);
    /// CARD is paid online at checkout, so the order is created already PAID.</summary>
    public Task<int> PlaceOnlineOrderAsync(int branchId,IEnumerable<CheckoutLine> lines,OnlineOrderInfo info)
    {
        if(info.PaymentMethod is not ("CASH" or "CARD")) throw new InvalidOperationException("Choose cash on delivery or pay by visa now.");
        if(info.PaymentMethod=="CARD" && string.IsNullOrWhiteSpace(info.PaymentReference)) throw new InvalidOperationException("The visa payment was not completed.");
        if(string.IsNullOrWhiteSpace(info.Address) || string.IsNullOrWhiteSpace(info.Phone)) throw new InvalidOperationException("Delivery address and phone are required.");
        return CreateSaleAsync(branchId,lines,info.CustomerName,info.PaymentMethod,info);
    }

    private async Task<int> CreateSaleAsync(int branchId,IEnumerable<CheckoutLine> lines,string who,string paymentMethod,OnlineOrderInfo? online)
    {
        var grouped=lines.GroupBy(x=>x.ProductId).Select(g=>new CheckoutLine(g.Key,g.Sum(x=>x.Quantity))).ToList();
        if(grouped.Count==0 || grouped.Any(x=>x.Quantity<=0)) throw new InvalidOperationException("Cart is empty or contains an invalid quantity.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var ids=grouped.Select(x=>x.ProductId).ToArray();
        var products=await db.Products.Where(p=>ids.Contains(p.Id)&&p.IsActive).ToDictionaryAsync(p=>p.Id);
        if(products.Count!=grouped.Count) throw new InvalidOperationException("One or more products are unavailable.");
        var stocks=await db.Inventory.Where(i=>i.BranchId==branchId&&ids.Contains(i.ProductId)).ToDictionaryAsync(i=>i.ProductId);
        var total=0d;
        foreach(var line in grouped)
        {
            var p=products[line.ProductId];
            if(!stocks.TryGetValue(p.Id,out var stock) || stock.QuantityInStock<line.Quantity) throw new InvalidOperationException($"Insufficient stock for {p.Name}.");
            total+=p.Price*line.Quantity;
        }
        var sale=new Sale{
            BranchId=branchId,SaleDate=DateTime.Now,CreatedAt=DateTime.Now,
            Source=online==null?"POS":"ONLINE",TotalAmount=Math.Round(total,2),
            Notes=online==null?$"Cashier: {who}":$"Online order: {who}"+(online.PaymentReference!=null?$" | Visa payment {online.PaymentReference}":""),
            CashierName=online==null?who:null,PaymentMethod=paymentMethod,
            PaymentStatus=online==null?"COMPLETED":online.PaymentReference!=null?"PAID":"PENDING"};
        if(online!=null)
        {
            sale.CustomerId=online.CustomerId;sale.CustomerName=online.CustomerName;sale.CustomerPhone=online.Phone.Trim();
            sale.DeliveryAddress=online.Address.Trim();sale.DeliveryStatus="PENDING";
        }
        db.Sales.Add(sale); await db.SaveChangesAsync();
        foreach(var line in grouped)
        {
            var p=products[line.ProductId]; var stock=stocks[p.Id];
            stock.QuantityInStock -= line.Quantity;
            if(stock.QuantityOnShelf.HasValue) stock.QuantityOnShelf = Math.Max(0, stock.QuantityOnShelf.Value - line.Quantity);
            stock.UpdatedAt = DateTime.Now;
            db.SaleItems.Add(new SaleItem{SaleId=sale.Id,ProductId=p.Id,Quantity=line.Quantity,UnitPrice=p.Price,Subtotal=p.Price*line.Quantity}); // must equal quantity*unit_price exactly (CK_sale_items_total), so no rounding
            db.StockMovements.Add(new StockMovement{ProductId=p.Id,BranchId=branchId,MovementType="SALE",Quantity=-line.Quantity,Reference=$"SALE-{sale.Id}",Employee=who,Reason=online==null?"POS checkout":"Online order",CreatedAt=DateTime.Now});
        }
        await db.SaveChangesAsync(); await tx.CommitAsync(); stockVisionSync.RequestSync(); return sale.Id;
    }

    /// <summary>Cancels an undelivered online order and puts the stock back into the order's branch.</summary>
    public async Task CancelOnlineOrderAsync(int saleId,string by)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var sale=await db.Sales.Include(s=>s.Items).FirstOrDefaultAsync(s=>s.Id==saleId && s.Source=="ONLINE") ?? throw new InvalidOperationException("Order not found.");
        if(sale.DeliveryStatus is "DELIVERED" or "CANCELLED") throw new InvalidOperationException("This order can no longer be cancelled.");
        var branchId=sale.BranchId ?? throw new InvalidOperationException("Order has no branch.");
        foreach(var item in sale.Items)
        {
            var inv=await db.Inventory.SingleOrDefaultAsync(i=>i.ProductId==item.ProductId&&i.BranchId==branchId);
            if(inv==null){inv=new Inventory{ProductId=item.ProductId,BranchId=branchId,QuantityInStock=0,UpdatedAt=DateTime.Now};db.Inventory.Add(inv);}
            inv.QuantityInStock+=item.Quantity; inv.UpdatedAt=DateTime.Now;
            db.StockMovements.Add(new StockMovement{ProductId=item.ProductId,BranchId=branchId,MovementType="RETURN",Quantity=item.Quantity,Reference=$"CANCEL-SALE-{saleId}",Employee=by,Reason="Online order cancelled",CreatedAt=DateTime.Now});
        }
        sale.DeliveryStatus="CANCELLED"; sale.PaymentStatus=sale.PaymentStatus=="PAID"?"REFUNDED":"CANCELLED"; // paid online -> money goes back (simulated refund)
        await db.SaveChangesAsync(); await tx.CommitAsync(); stockVisionSync.RequestSync();
    }
}
