using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using System.Data;

namespace RetailManagementSystem.Services;
/// <summary>After every committed stock change a StockVision sync is queued so each branch's quantities there stay current.</summary>
public class InventoryService(RetailDbContext db, ProductSyncTrigger stockVisionSync)
{
    public async Task ReceiveAsync(int branchId,int productId,int quantity,string? batch,string employee,DateTime? expiry)
    {
        if(quantity<=0) throw new InvalidOperationException("Quantity must be positive.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var product=await db.Products.SingleOrDefaultAsync(x=>x.Id==productId && x.IsActive) ?? throw new InvalidOperationException("Product not found or inactive.");
        var inventory=await db.Inventory.SingleOrDefaultAsync(x=>x.ProductId==productId && x.BranchId==branchId);
        if(inventory is null){ inventory=new Inventory{ProductId=productId,BranchId=branchId,QuantityInStock=0,UpdatedAt=DateTime.Now}; db.Inventory.Add(inventory); }
        inventory.QuantityInStock=checked(inventory.QuantityInStock+quantity); inventory.UpdatedAt=DateTime.Now;
        db.StockMovements.Add(new StockMovement{ProductId=productId,BranchId=branchId,MovementType="RECEIVE",Quantity=quantity,UnitCost=product.PurchasePrice,BatchNumber=batch,Employee=employee,ExpirationDate=expiry,Reason="Stock received",CreatedAt=DateTime.Now});
        await db.SaveChangesAsync(); await tx.CommitAsync(); stockVisionSync.RequestSync();
    }

    /// <summary>Employee confirms a receiving task assigned to them: stock + movement + task status in ONE transaction.</summary>
    public async Task CompleteReceivingTaskAsync(int taskId,int userId,string employeeName)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var task=await db.ReceivingTasks.Include(t=>t.Product).SingleOrDefaultAsync(t=>t.Id==taskId&&t.AssignedToUserId==userId&&t.Status=="PENDING")
            ?? throw new InvalidOperationException("This receiving task was not found, is not assigned to you, or is already closed.");
        if(task.Product is null || !task.Product.IsActive) throw new InvalidOperationException("Product not found or inactive.");
        var inventory=await db.Inventory.SingleOrDefaultAsync(x=>x.ProductId==task.ProductId&&x.BranchId==task.BranchId);
        if(inventory is null){ inventory=new Inventory{ProductId=task.ProductId,BranchId=task.BranchId,QuantityInStock=0,UpdatedAt=DateTime.Now}; db.Inventory.Add(inventory); }
        inventory.QuantityInStock=checked(inventory.QuantityInStock+task.Quantity); inventory.UpdatedAt=DateTime.Now;
        db.StockMovements.Add(new StockMovement{ProductId=task.ProductId,BranchId=task.BranchId,MovementType="RECEIVE",Quantity=task.Quantity,UnitCost=task.Product.PurchasePrice,BatchNumber=task.BatchNumber,Employee=employeeName,ExpirationDate=task.ExpirationDate,Reason=$"Stock received (task #{task.Id}, assigned by {task.CreatedBy})",CreatedAt=DateTime.Now});
        task.Status="COMPLETED"; task.CompletedAt=DateTime.Now;
        await db.SaveChangesAsync(); await tx.CommitAsync(); stockVisionSync.RequestSync();
    }
}
