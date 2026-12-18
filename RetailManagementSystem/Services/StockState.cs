namespace RetailManagementSystem.Services;

/// <summary>One rule for the stock status shown everywhere (inventory, reports, dashboard).</summary>
public static class StockState
{
    public const string InStock = "In stock";
    public const string Low = "Low stock";
    public const string Out = "Out of stock";

    public static string Of(int quantity, int minimum) =>
        quantity <= 0 ? Out : quantity <= minimum ? Low : InStock;

    public static string Css(string state) => state switch { Out => "danger", Low => "warning", _ => "ok" };
}
