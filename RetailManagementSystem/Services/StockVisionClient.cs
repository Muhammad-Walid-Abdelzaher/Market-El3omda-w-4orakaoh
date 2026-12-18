using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RetailManagementSystem.Services;

public sealed record StockVisionProduct(int Id, string Name, string? Brand, string? Barcode);
public sealed record StockVisionBranch(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("address")] string? Address,
    [property: JsonPropertyName("phone")] string? Phone,
    [property: JsonPropertyName("is_active")] bool IsActive,
    [property: JsonPropertyName("is_main_store")] bool IsMainStore);

public sealed record StockVisionProductCreate(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("brand")] string? Brand,
    [property: JsonPropertyName("barcode")] string Barcode,
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("size")] string Size,
    [property: JsonPropertyName("purchase_price")] double PurchasePrice,
    [property: JsonPropertyName("selling_price")] double SellingPrice,
    [property: JsonPropertyName("minimum_stock")] int MinimumStock,
    [property: JsonPropertyName("quantity")] int Quantity,
    [property: JsonPropertyName("branch_id")] int BranchId,
    [property: JsonPropertyName("branch_name")] string BranchName,
    [property: JsonPropertyName("is_active")] bool IsActive);

public class StockVisionClient(HttpClient http)
{
    public Uri? BaseAddress => http.BaseAddress;

    public string ResolveUrl(string? maybeRelative)
    {
        if (string.IsNullOrWhiteSpace(maybeRelative)) return string.Empty;
        if (Uri.TryCreate(maybeRelative, UriKind.Absolute, out var absolute)) return absolute.ToString();
        return http.BaseAddress is null ? maybeRelative : new Uri(http.BaseAddress, maybeRelative).ToString();
    }

    public async Task<JsonDocument> AnalyzeAsync(Stream image, string fileName, string contentType, string? shelfLocation, double confidence, int branchId, string branchName, CancellationToken ct = default)
    {
        using var form = new MultipartFormDataContent();
        var file = new StreamContent(image);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", Path.GetFileName(fileName));
        if (!string.IsNullOrWhiteSpace(shelfLocation)) form.Add(new StringContent(shelfLocation.Trim()), "shelf_location");
        form.Add(new StringContent(confidence.ToString(System.Globalization.CultureInfo.InvariantCulture)), "confidence");
        form.Add(new StringContent(branchId.ToString(System.Globalization.CultureInfo.InvariantCulture)), "branch_id");
        form.Add(new StringContent(branchName), "branch_name");

        using var response = await http.PostAsync("api/vision/analyze", form, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"StockVision returned {(int)response.StatusCode}: {ExtractError(body)}", null, response.StatusCode);

        return JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
    }

    /// <summary>
    /// Fetches an image StockVision saved under /uploads/shelf-analysis/, so the MVC app can serve it to the browser
    /// itself (the browser never needs to reach StockVision directly). Returns null if the path is not allowed or missing.
    /// </summary>
    public async Task<(byte[] Bytes, string ContentType)?> GetShelfImageAsync(string path, CancellationToken ct = default)
    {
        if (!IsShelfImagePath(path)) return null;
        using var response = await http.GetAsync(path.TrimStart('/'), ct);
        if (!response.IsSuccessStatusCode) return null;
        var contentType = response.Content.Headers.ContentType?.MediaType ?? "";
        if (!contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return null;
        return (await response.Content.ReadAsByteArrayAsync(ct), contentType);
    }

    /// <summary>Only plain file names inside /uploads/shelf-analysis/ are allowed (no folders, no "..").</summary>
    public static bool IsShelfImagePath(string? path) =>
        !string.IsNullOrEmpty(path)
        && System.Text.RegularExpressions.Regex.IsMatch(path, @"^/uploads/shelf-analysis/[A-Za-z0-9_\-]+\.(jpg|jpeg|png|webp)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public async Task<JsonDocument> GetAnalysesAsync(CancellationToken ct = default)
    {
        using var response = await http.GetAsync("api/vision/analyses", ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"StockVision returned {(int)response.StatusCode}: {ExtractError(body)}", null, response.StatusCode);
        return JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "[]" : body);
    }

    public async Task<List<StockVisionProduct>> GetProductsAsync(CancellationToken ct = default)
    {
        using var response = await http.GetAsync("api/products", ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"StockVision returned {(int)response.StatusCode}: {ExtractError(body)}", null, response.StatusCode);

        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "[]" : body);
        var products = new List<StockVisionProduct>();
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return products;

        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            products.Add(new StockVisionProduct(
                ReadInt(item, "id"),
                ReadString(item, "name") ?? string.Empty,
                ReadString(item, "brand"),
                ReadString(item, "barcode")));
        }
        return products;
    }

    public async Task SyncBranchAsync(StockVisionBranch branch, CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(branch);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await http.PostAsync("api/branches/sync", content, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"StockVision returned {(int)response.StatusCode}: {ExtractError(body)}", null, response.StatusCode);
    }

    public async Task SyncProductAsync(StockVisionProductCreate product, CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(product);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await http.PutAsync("api/products/sync", content, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"StockVision returned {(int)response.StatusCode}: {ExtractError(body)}", null, response.StatusCode);
    }

    private static string? ReadString(JsonElement item, string property) =>
        item.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int ReadInt(JsonElement item, string property) =>
        item.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : 0;

    private static string ExtractError(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return "empty response body.";
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                if (doc.RootElement.TryGetProperty("detail", out var detail))
                {
                    if (detail.ValueKind == JsonValueKind.String) return detail.GetString() ?? body;
                    return detail.ToString();
                }
                if (doc.RootElement.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
                    return message.GetString() ?? body;
            }
        }
        catch (JsonException) { }
        return body.Length > 500 ? body[..500] + "..." : body;
    }
}
