using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;

namespace RetailManagementSystem.Services;
public class AuditService(RetailDbContext db, IHttpContextAccessor accessor, ILogger<AuditService> logger)
{
    public async Task WriteAsync(string action, string entity, string? entityId = null, string? details = null)
    {
        try
        {
            var user = accessor.HttpContext?.User;
            var entry = new AuditLog
            {
                UserId = user?.FindFirstValue(ClaimTypes.NameIdentifier) ?? "system",
                UserName = user?.Identity?.Name ?? "system",
                Action = action, EntityName = entity, EntityId = entityId,
                Details = details, CreatedAt = DateTime.Now
            };
            db.AuditLogs.Add(entry);
            try { await db.SaveChangesAsync(); }
            catch { db.Entry(entry).State = EntityState.Detached; throw; }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not write audit entry {Action} for {Entity} {EntityId}", action, entity, entityId);
        }
    }
}
