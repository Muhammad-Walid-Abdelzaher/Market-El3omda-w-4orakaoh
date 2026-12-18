using System.ComponentModel.DataAnnotations;
using RetailManagementSystem.Models;

namespace RetailManagementSystem.ViewModels;
public class ChartPoint { public string Label {get;set;}=""; public double Value {get;set;} }
public class StockReviewRow { public string Name {get;set;}=""; public string? Sku {get;set;} public int OnHand {get;set;} public int Minimum {get;set;} public string State {get;set;}=""; }
public class DashboardVm
{
    public string ScopeName {get;set;}="All branches"; public bool IsAllBranches {get;set;}
    /// <summary>Distinct products that currently have stock in this branch (or in any branch when viewing all).</summary>
    public int ProductTypes {get;set;}
    public int InStock {get;set;} public int LowStock {get;set;} public int OutOfStock {get;set;}
    public int OpenAlerts {get;set;} public double TodaySales {get;set;}
    public List<StockReviewRow> ReviewRows {get;set;}=[]; public List<Sale> RecentSales {get;set;}=[];
    public List<ChartPoint> Last7Days {get;set;}=[]; public List<ChartPoint> TopProducts {get;set;}=[]; public List<ChartPoint> BranchSales {get;set;}=[];
    public int ShelfScans30Days {get;set;} public int PendingDetections {get;set;}
    public List<SlowMoverRow> SlowMovers {get;set;}=[];

    // ---- Returns & profit ----
    /// <summary>Profit = (sales revenue − cost at purchase price) − (refunds − cost of returned units).</summary>
    public double ProfitToday {get;set;} public double Profit30 {get;set;}
    public double NetRevenue30 {get;set;} public double Margin30 {get;set;}
    public double ReturnsToday {get;set;} public int ReturnsTodayCount {get;set;}
    public double Returns30 {get;set;} public int Returns30Count {get;set;} public int ReturnedUnits30 {get;set;}
    public double ReturnRate30 {get;set;}
    public List<ChartPoint> ProfitLast7Days {get;set;}=[];
    public List<ChartPoint> TopReturned {get;set;}=[];
}
public class InventoryReportRow { public string BranchName {get;set;}=""; public Product Product {get;set;}=new(); public int QuantityInStock {get;set;} public int? QuantityOnShelf {get;set;} public string State {get;set;}=""; }
public class ProductFormVm
{
    public int? Id { get; set; }
    [Required, MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(100)] public string? Brand { get; set; }
    [MaxLength(50)] public string? Sku { get; set; }
    [Required, MaxLength(50)] public string Barcode { get; set; } = "";
    [Range(0.01, 100000000)] public double Price { get; set; }
    [Range(0, 100000000)] public double PurchasePrice { get; set; }
    [Required, MaxLength(100)] public string Size { get; set; } = "";
    [Required] public int? CategoryId { get; set; }
    public string? Description { get; set; }
    [Range(0, 1000000)] public int MinStockLevel { get; set; }
    [MaxLength(100)] public string? ShelfLocation { get; set; }
    public string? ExistingImagePath { get; set; }
    [Required(ErrorMessage = "A product image is required.")]
    public IFormFile? Image { get; set; }
}
public class ReceiveStockVm { [Required] public int ProductId {get;set;} [Range(1,1000000)] public int Quantity {get;set;} public string? BatchNumber {get;set;} public DateTime? ExpirationDate {get;set;} public string? Employee {get;set;}="Staff"; public int? AssignedEmployeeId {get;set;} }
public class PosVm { public string? Barcode {get;set;} public List<PosLineVm> Items {get;set;}=[]; public string Cashier {get;set;}="Cashier"; [Required] public string PaymentMethod {get;set;}="CASH"; }
public class PosLineVm { public int ProductId {get;set;} public string ProductName {get;set;}=""; public int Quantity {get;set;} public double UnitPrice {get;set;} public int Available {get;set;} public double Subtotal=>Quantity*UnitPrice; }
public class ShelfUploadVm { [Required] public IFormFile? Image {get;set;} [MaxLength(100)] public string? ShelfLocation {get;set;} [Range(.01,1)] public double Confidence {get;set;}=.25; [Required] public bool ShelfOnlyImageConfirmed {get;set;} }

/// <summary>A product that has stock but sold little or nothing in the last 30 days.</summary>
public class SlowMoverRow { public string Name { get; set; } = ""; public int UnitsSold { get; set; } public int OnHand { get; set; } public DateTime? LastSold { get; set; } }

public class StoreIndexVm { public string BranchName { get; set; } = ""; public List<StoreProductVm> Products { get; set; } = []; public List<Category> Categories { get; set; } = []; public int? CategoryId { get; set; } public string? Query { get; set; } public bool StoreAvailable { get; set; } = true; }
public class StoreProductVm { public Product Product { get; set; } = new(); public int Available { get; set; } }
public class CartLineVm { public Product Product { get; set; } = new(); public int Quantity { get; set; } public int Available { get; set; } public double Subtotal => Math.Round(Product.Price * Quantity, 2); }
public class CartVm { public List<CartLineVm> Lines { get; set; } = []; public double Total => Math.Round(Lines.Sum(l => l.Subtotal), 2); public string BranchName { get; set; } = ""; }
public class CheckoutVm
{
    [Required, StringLength(160)] public string CustomerName { get; set; } = "";
    [Required, StringLength(40)] public string Phone { get; set; } = "";
    [Required, StringLength(300)] public string Address { get; set; } = "";
    [Required] public string PaymentMethod { get; set; } = "CASH";
    // Visa (simulated) — only used when PaymentMethod == "CARD"; never stored.
    [StringLength(23)] public string? CardNumber { get; set; }
    [StringLength(80)] public string? CardHolder { get; set; }
    [StringLength(7)] public string? CardExpiry { get; set; }
    [StringLength(4)] public string? CardCvv { get; set; }
}
