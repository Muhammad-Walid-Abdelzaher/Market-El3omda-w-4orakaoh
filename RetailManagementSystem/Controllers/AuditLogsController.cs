using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Services;
namespace RetailManagementSystem.Controllers;
[Authorize(Roles=AppRoles.Admin)]
public class AuditLogsController(RetailDbContext db):Controller
{ public async Task<IActionResult> Index()=>View(await db.AuditLogs.OrderByDescending(x=>x.CreatedAt).Take(500).ToListAsync()); }
