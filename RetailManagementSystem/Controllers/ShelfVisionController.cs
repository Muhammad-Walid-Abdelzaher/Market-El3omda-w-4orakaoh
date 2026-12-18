using Microsoft.AspNetCore.Authorization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using RetailManagementSystem.Services;
using RetailManagementSystem.ViewModels;

namespace RetailManagementSystem.Controllers;

// Permissions only: just the Employee role may use Shelf Vision. The AI/HTTP logic below is untouched.
[Authorize(Roles = AppRoles.Employee)]
public class ShelfVisionController(RetailDbContext db, StockVisionClient ai, AuditService audit, BranchContext branch) : Controller
{
    public async Task<IActionResult> Index()
    {
        var scope = branch.ScopeBranchId;
        var analyses = await db.ShelfObservations.Where(x => x.BranchId == scope).OrderByDescending(x => x.CapturedAt).Take(10).ToListAsync();
        ViewBag.Analyses = analyses;
        ViewBag.BaseUrl = ai.BaseAddress?.ToString()?.TrimEnd('/');
        return View();
    }

    [HttpGet]
    public IActionResult Analyze() => View(new ShelfUploadVm());

    /// <summary>Serves a StockVision analysis image through the MVC app, so pages work wherever StockVision runs.</summary>
    [HttpGet, ResponseCache(Duration = 86400, Location = ResponseCacheLocation.Client)]
    public async Task<IActionResult> Image(string path, CancellationToken ct)
    {
        if (!StockVisionClient.IsShelfImagePath(path)) return NotFound();
        try
        {
            var image = await ai.GetShelfImageAsync(path, ct);
            return image is { } img ? File(img.Bytes, img.ContentType) : NotFound();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(15 * 1024 * 1024)]
    public async Task<IActionResult> Analyze(ShelfUploadVm vm, CancellationToken ct)
    {
        if (vm.Image == null || vm.Image.Length == 0) ModelState.AddModelError(nameof(vm.Image), "Choose a shelf image.");
        if (vm.Image != null && vm.Image.Length > 15 * 1024 * 1024) ModelState.AddModelError(nameof(vm.Image), "Maximum file size is 15 MB.");
        if (!vm.ShelfOnlyImageConfirmed) ModelState.AddModelError(nameof(vm.ShelfOnlyImageConfirmed), "Confirm that the uploaded image contains only the shelf area.");
        if (!ModelState.IsValid) return View(vm);

        var ext = Path.GetExtension(vm.Image!.FileName).ToLowerInvariant();
        if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp"))
        {
            ModelState.AddModelError(nameof(vm.Image), "Only JPG, PNG and WEBP images are accepted.");
            return View(vm);
        }

        try
        {
            using var stream = vm.Image.OpenReadStream();
            var contentType = ext switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => throw new InvalidOperationException("Unsupported image format.")
            };

            var branchId = branch.RequireUserBranchId();
            var branchName = await db.Branches.Where(b => b.Id == branchId).Select(b => b.Name).FirstOrDefaultAsync(ct) ?? $"Branch {branchId}";
            using var result = await ai.AnalyzeAsync(stream, vm.Image.FileName, contentType, vm.ShelfLocation, vm.Confidence, branchId, branchName, ct);
            var root = result.RootElement;
            // Store StockVision's relative path (not a full URL), so old analyses keep working if the StockVision address changes.
            var rawImage = ReadString(root, "annotated_image_url") ?? ReadString(root, "image_url");
            var imagePath = ToShelfImagePath(rawImage);
            var imageUrl = ResolveImageUrl(rawImage);
            var note = root.GetRawText();

            var observation = new ShelfObservation
            {
                BranchId = branch.RequireUserBranchId(),
                ImagePath = imagePath ?? "StockVision analysis",
                ShelfLocation = string.IsNullOrWhiteSpace(vm.ShelfLocation) ? ReadString(root, "shelf_location") : vm.ShelfLocation.Trim(),
                Status = "COMPLETED",
                Notes = note,
                CapturedAt = DateTime.Now,
                ProcessedAt = DateTime.Now
            };
            db.ShelfObservations.Add(observation);
            await db.SaveChangesAsync(ct);

            var imageWidth = ReadDouble(root, "image_width");
            var imageHeight = ReadDouble(root, "image_height");
            if (root.TryGetProperty("detections", out var detections) && detections.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in detections.EnumerateArray())
                {
                    var detection = ParseDetection(item, observation.Id, imageWidth, imageHeight);
                    if (detection != null) db.Detections.Add(detection);
                }
                await db.SaveChangesAsync(ct);
            }

            await audit.WriteAsync("AI_ANALYZE", "ShelfObservation", observation.Id.ToString(),
                "AI detections stored for staff review; inventory was not changed.");

            ViewBag.ObservationId = observation.Id;
            ViewBag.AnnotatedImageUrl = imageUrl;
            ViewBag.Result = JsonDocument.Parse(note);
            return View("Result");
        }
        catch (HttpRequestException ex)
        {
            ModelState.AddModelError("", $"AI service unavailable or returned an error: {ex.Message}");
            return View(vm);
        }
        catch (TaskCanceledException)
        {
            ModelState.AddModelError("", "The AI service request timed out. Make sure StockVision is running and try again.");
            return View(vm);
        }
        catch (Exception ex)
        {
            ModelState.AddModelError("", $"Could not analyze image: {ex.Message}");
            return View(vm);
        }
    }

    public async Task<IActionResult> History()
    {
        ViewBag.BaseUrl = ai.BaseAddress?.ToString()?.TrimEnd('/');
        var scope = branch.ScopeBranchId;
        return View(await db.ShelfObservations.Where(x => x.BranchId == scope).OrderByDescending(x => x.CapturedAt).Take(50).ToListAsync());
    }

    public async Task<IActionResult> Review(int id)
    {
        var scope = branch.ScopeBranchId;
        var observation = await db.ShelfObservations.FirstOrDefaultAsync(x => x.Id == id && x.BranchId == scope);
        if (observation == null) return NotFound();
        ViewBag.Observation = observation;
        ViewBag.AnnotatedImageUrl = ResolveStoredImage(observation);
        ViewBag.BaseUrl = ai.BaseAddress?.ToString()?.TrimEnd('/');
        return View(await db.Detections.Where(x => x.ObservationId == id).OrderBy(x => x.Id).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteObservation(int id)
    {
        var scope = branch.ScopeBranchId;
        var observation = await db.ShelfObservations.FirstOrDefaultAsync(x => x.Id == id && x.BranchId == scope);
        if (observation == null) return NotFound();

        var detections = await db.Detections.Where(x => x.ObservationId == id).ToListAsync();
        db.Detections.RemoveRange(detections);
        db.ShelfObservations.Remove(observation);
        await db.SaveChangesAsync();
        await audit.WriteAsync("DELETE_SHELF_OBSERVATION", "ShelfObservation", id.ToString(),
            observation.ShelfLocation ?? "Shelf observation deleted.");

        TempData["Success"] = $"Shelf #{id} and its detections were deleted.";
        return RedirectToAction(nameof(History));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateDetection(int id, string status, int? verifiedQuantity, string? employeeNotes)
    {
        var scope = branch.ScopeBranchId;
        var detection = await db.Detections.FindAsync(id);
        if (detection == null || !await db.ShelfObservations.AnyAsync(o => o.Id == detection.ObservationId && o.BranchId == scope)) return NotFound();
        if (status is not ("PENDING" or "CONFIRMED" or "CORRECTED" or "REJECTED"))
        {
            TempData["Error"] = "Choose a valid review status (Pending, Confirmed, Corrected or Rejected).";
            return RedirectToAction(nameof(Review), new { id = detection.ObservationId });
        }

        if (verifiedQuantity.HasValue && verifiedQuantity.Value < 0)
        {
            TempData["Error"] = "Verified quantity cannot be negative.";
            return RedirectToAction(nameof(Review), new { id = detection.ObservationId });
        }

        detection.Status = status;
        detection.VerifiedQuantity = verifiedQuantity;
        detection.EmployeeNotes = string.IsNullOrWhiteSpace(employeeNotes) ? null : employeeNotes.Trim();
        detection.ReviewedAt = status == "PENDING" ? null : DateTime.Now;
        await db.SaveChangesAsync();
        await audit.WriteAsync("REVIEW_DETECTION", "Detection", id.ToString(),
            $"{status}; verified quantity={verifiedQuantity}. No inventory update was performed.");

        TempData["Success"] = status == "PENDING"
            ? "Notes/quantity saved. Detection is still marked PENDING (no decision yet). Inventory was not changed."
            : $"Detection marked {status}. Inventory was not changed.";
        return RedirectToAction(nameof(Review), new { id = detection.ObservationId });
    }

    private Detection? ParseDetection(JsonElement item, int observationId, double? imageWidth, double? imageHeight)
    {
        if (item.ValueKind != JsonValueKind.Object) return null;

        string label = ReadString(item, "label")
            ?? ReadString(item, "class_name")
            ?? ReadString(item, "name")
            ?? "unmatched";
        label = label.Trim();
        if (label.Length == 0) label = "unmatched";
        if (label.Length > 200) label = label[..200];

        var confidence = Math.Clamp(ReadDouble(item, "confidence") ?? 0, 0, 1);
        var (x, y, w, h) = ReadBoundingBox(item, imageWidth, imageHeight);

        return new Detection
        {
            ObservationId = observationId,
            Label = label,
            Confidence = confidence,
            BboxX = x,
            BboxY = y,
            BboxWidth = w,
            BboxHeight = h,
            Status = "PENDING"
        };
    }

    private static (double X, double Y, double W, double H) ReadBoundingBox(JsonElement item, double? imageWidth, double? imageHeight)
    {
        if (item.TryGetProperty("bbox", out var bbox) && bbox.ValueKind == JsonValueKind.Array)
        {
            var arr = bbox.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Number).Select(v => v.GetDouble()).ToArray();
            if (arr.Length >= 4)
            {
                var x1 = arr[0]; var y1 = arr[1]; var x2 = arr[2]; var y2 = arr[3];
                var w = Math.Max(0, x2 - x1);
                var h = Math.Max(0, y2 - y1);
                if (imageWidth.HasValue && imageWidth.Value > 0 && imageHeight.HasValue && imageHeight.Value > 0 && (x2 > 1 || y2 > 1 || w > 1 || h > 1))
                    return (Clamp01(x1 / imageWidth.Value), Clamp01(y1 / imageHeight.Value), Clamp01(w / imageWidth.Value), Clamp01(h / imageHeight.Value));
                return (Clamp01(x1), Clamp01(y1), Clamp01(w), Clamp01(h));
            }
        }
        if (item.TryGetProperty("bbox", out var bboxObj) && bboxObj.ValueKind == JsonValueKind.Object)
        {
            var x1 = ReadDouble(bboxObj, "x1") ?? ReadDouble(bboxObj, "x");
            var y1 = ReadDouble(bboxObj, "y1") ?? ReadDouble(bboxObj, "y");
            var x2 = ReadDouble(bboxObj, "x2");
            var y2 = ReadDouble(bboxObj, "y2");
            var w = ReadDouble(bboxObj, "width") ?? ReadDouble(bboxObj, "w");
            var h = ReadDouble(bboxObj, "height") ?? ReadDouble(bboxObj, "h");
            if (x1.HasValue && y1.HasValue && x2.HasValue && y2.HasValue)
                return (Clamp01(x1.Value), Clamp01(y1.Value), Clamp01(Math.Max(0, x2.Value - x1.Value)), Clamp01(Math.Max(0, y2.Value - y1.Value)));
            if (x1.HasValue && y1.HasValue && w.HasValue && h.HasValue)
                return (Clamp01(x1.Value), Clamp01(y1.Value), Clamp01(w.Value), Clamp01(h.Value));
        }
        var fx = ReadDouble(item, "bbox_x") ?? ReadDouble(item, "x") ?? 0;
        var fy = ReadDouble(item, "bbox_y") ?? ReadDouble(item, "y") ?? 0;
        var fw = ReadDouble(item, "bbox_width") ?? ReadDouble(item, "width") ?? 0;
        var fh = ReadDouble(item, "bbox_height") ?? ReadDouble(item, "height") ?? 0;
        return (Clamp01(fx), Clamp01(fy), Clamp01(fw), Clamp01(fh));
    }

    private string? ResolveStoredImage(ShelfObservation observation)
    {
        var candidate = observation.ImagePath;
        if (!string.IsNullOrWhiteSpace(candidate) && (candidate.StartsWith("http", StringComparison.OrdinalIgnoreCase) || candidate.StartsWith("/")))
            return ResolveImageUrl(candidate);

        if (!string.IsNullOrWhiteSpace(observation.Notes))
        {
            try
            {
                using var doc = JsonDocument.Parse(observation.Notes);
                var fromNotes = ReadString(doc.RootElement, "annotated_image_url") ?? ReadString(doc.RootElement, "image_url");
                return ResolveImageUrl(fromNotes);
            }
            catch (JsonException) { }
        }
        return null;
    }

    /// <summary>Turns a StockVision image reference into a URL on this app (see <see cref="Image"/>).</summary>
    private string? ResolveImageUrl(string? maybeRelative)
    {
        var path = ToShelfImagePath(maybeRelative);
        if (path != null) return Url.Action(nameof(Image), new { path });
        // Anything else (unexpected format): fall back to the old direct link.
        if (string.IsNullOrWhiteSpace(maybeRelative)) return null;
        var resolved = ai.ResolveUrl(maybeRelative);
        return string.IsNullOrWhiteSpace(resolved) ? null : resolved;
    }

    /// <summary>"/uploads/shelf-analysis/x.jpg" from either that path or a full URL on any host (older rows stored full URLs).</summary>
    private static string? ToShelfImagePath(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var path = Uri.TryCreate(value, UriKind.Absolute, out var abs) && (abs.Scheme == Uri.UriSchemeHttp || abs.Scheme == Uri.UriSchemeHttps)
            ? abs.AbsolutePath
            : value.Trim();
        return StockVisionClient.IsShelfImagePath(path) ? path : null;
    }

    private static double Clamp01(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return 0;
        if (value < 0) return 0;
        if (value > 1) return 1;
        return value;
    }

    private static string? ReadString(JsonElement e, string name)
        => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static double? ReadDouble(JsonElement e, string name)
        => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) ? d : null;
}
