using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;

namespace RetailManagementSystem.Services;

public sealed class ProductSyncResult
{
    public int Created { get; set; }
    public int Updated { get; set; }
    public int SkippedExisting { get; set; }
    public int SkippedIncomplete { get; set; }
    public int SkippedDuplicate { get; set; }
    public int Failed { get; set; }
    public string? Error { get; set; }
    public bool RetryableFailure { get; set; }
    public List<string> CreatedNames { get; } = [];
    public List<string> SkippedNames { get; } = [];
    public List<string> Failures { get; } = [];
}
public sealed class ProductSyncService(RetailDbContext db, StockVisionClient stockVision, ILogger<ProductSyncService> logger)
{
    public async Task<ProductSyncResult> SyncAsync(CancellationToken ct = default)
    {
        var result = new ProductSyncResult();

        List<StockVisionProduct> remoteProducts;
        try
        {
            remoteProducts = await stockVision.GetProductsAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            result.Error = $"Could not read the StockVision product catalog: {ex.Message}";
            result.RetryableFailure = IsTransientFailure(ex);
            return result;
        }

        var remoteBarcodes = remoteProducts
            .Select(p => p.Barcode?.Trim())
            .Where(b => !string.IsNullOrWhiteSpace(b))
            .Select(b => b!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var localProducts = await db.Products
            .Include(p => p.Category)
            .OrderBy(p => p.Name)
            .ToListAsync(ct);
        var inventoryByBranch = await db.Inventory.AsNoTracking()
            .ToDictionaryAsync(row => (row.ProductId, row.BranchId), row => row.QuantityInStock, ct);

        var branches = await db.Branches.OrderBy(b => b.Id).ToListAsync(ct);
        var activeBranches = branches.Where(b => b.IsActive).ToList();
        if (activeBranches.Count == 0)
        {
            result.Error = "No active MVC branches are available to synchronize with StockVision.";
            return result;
        }
        foreach (var branch in branches)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await stockVision.SyncBranchAsync(new StockVisionBranch(
                    branch.Id, branch.Name.Trim(), branch.Address, branch.Phone, branch.IsActive, branch.IsMainStore), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                result.Failed++;
                result.RetryableFailure |= IsTransientFailure(ex);
                result.Failures.Add($"Branch {branch.Name}: {ex.Message}");
                logger.LogWarning(ex, "StockVision branch sync failed for branch {BranchId}", branch.Id);
            }
        }

        var seenBarcodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var product in localProducts)
        {
            ct.ThrowIfCancellationRequested();

            var barcode = product.Barcode?.Trim();
            var category = product.Category?.Name?.Trim();
            var size = product.Size?.Trim();

            if (string.IsNullOrWhiteSpace(barcode)
                || string.IsNullOrWhiteSpace(category)
                || string.IsNullOrWhiteSpace(size)
                || product.Price <= 0)
            {
                result.SkippedIncomplete++;
                result.SkippedNames.Add($"{product.Name} (missing barcode/category/size or price)");
                continue;
            }

            if (!seenBarcodes.Add(barcode))
            {
                result.SkippedDuplicate++;
                result.SkippedNames.Add($"{product.Name} (duplicate barcode {barcode})");
                continue;
            }

            var existedBeforeSync = remoteBarcodes.Contains(barcode);
            var succeededForAnyBranch = false;
            foreach (var branch in activeBranches)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    await stockVision.SyncProductAsync(new StockVisionProductCreate(
                        Name: product.Name.Trim(),
                        Brand: string.IsNullOrWhiteSpace(product.Brand) ? null : product.Brand.Trim(),
                        Barcode: barcode,
                        Category: category,
                        Size: size,
                        PurchasePrice: Math.Max(0, product.PurchasePrice),
                        SellingPrice: product.Price,
                        MinimumStock: Math.Max(0, product.MinStockLevel),
                        Quantity: inventoryByBranch.GetValueOrDefault((product.Id, branch.Id)),
                        BranchId: branch.Id,
                        BranchName: branch.Name.Trim(),
                        IsActive: product.IsActive), ct);
                    succeededForAnyBranch = true;
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    result.Failed++;
                    result.RetryableFailure |= IsTransientFailure(ex);
                    result.Failures.Add($"{product.Name} / {branch.Name}: {ex.Message}");
                    logger.LogWarning(ex, "StockVision product sync failed for product {ProductId} ({ProductName}) in branch {BranchId}", product.Id, product.Name, branch.Id);
                }
            }

            if (!succeededForAnyBranch) continue;
            remoteBarcodes.Add(barcode);
            if (existedBeforeSync) result.Updated++;
            else if (product.IsActive) { result.Created++; result.CreatedNames.Add(product.Name); }
            else result.Updated++;
        }

        return result;
    }

    private static bool IsTransientFailure(Exception exception) => exception switch
    {
        TaskCanceledException => true,
        HttpRequestException { StatusCode: null } => true,
        HttpRequestException { StatusCode: System.Net.HttpStatusCode.RequestTimeout } => true,
        HttpRequestException { StatusCode: System.Net.HttpStatusCode.TooManyRequests } => true,
        HttpRequestException { StatusCode: >= System.Net.HttpStatusCode.InternalServerError } => true,
        _ => false
    };
}
