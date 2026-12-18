using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Data;
using RetailManagementSystem.Models;
using RetailManagementSystem.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute());
});
builder.Services.AddHttpContextAccessor();
if (!builder.Environment.IsDevelopment())
{
    // The host recycles the app often; without saved keys every restart invalidates all sign-in cookies
    // and forms (users get signed out). Keys live outside wwwroot, so they are never served.
    builder.Services.AddDataProtection()
        .SetApplicationName("El3omdaMarket")
        .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "DataProtection-Keys")));
}
builder.Services.AddDbContext<RetailDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("RetailDatabase")));
builder.Services.AddIdentity<ApplicationUser, IdentityRole<int>>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
})
.AddEntityFrameworkStores<RetailDbContext>()
.AddDefaultTokenProviders();
builder.Services.AddScoped<IUserClaimsPrincipalFactory<ApplicationUser>, AppClaimsFactory>();
builder.Services.AddScoped<BranchContext>();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(o => { o.Cookie.HttpOnly = true; o.Cookie.IsEssential = true; o.IdleTimeout = TimeSpan.FromHours(4); });
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
});
builder.Services.AddAuthorization(options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddHttpClient<StockVisionClient>(client =>
{
    var baseUrl = builder.Configuration["StockVision:BaseUrl"] ?? "http://127.0.0.1:8000/";
    client.BaseAddress = new Uri(baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/");
    client.Timeout = TimeSpan.FromSeconds(90);
    // Free ngrok tunnels answer browser-like requests with a warning page; this header skips it. Ignored elsewhere.
    client.DefaultRequestHeaders.Add("ngrok-skip-browser-warning", "1");
});
builder.Services.AddScoped<PosService>();
builder.Services.AddSingleton<FakePaymentGateway>();
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection("Email:Smtp"));
builder.Services.AddSingleton<EmailSender>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<ProductSyncService>();
builder.Services.AddSingleton<ProductSyncTrigger>();
builder.Services.AddHostedService<ProductSyncBackgroundService>();

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute(name: "default", pattern: "{controller=Dashboard}/{action=Index}/{id?}");
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<RetailDbContext>();
    await DatabaseStartupTasks.RemoveProductDatesAsync(db);
    await DatabaseStartupTasks.AllowOnlineSalesAsync(db);
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<int>>>();
    // One-time, non-destructive rename of the old role names (users keep their role).
    foreach (var (oldName, newName) in new[] { ("Owner", AppRoles.Admin), ("StockStaff", AppRoles.Employee) })
    {
        var old = await roleManager.FindByNameAsync(oldName);
        if (old != null && !await roleManager.RoleExistsAsync(newName)) { old.Name = newName; await roleManager.UpdateAsync(old); }
    }
    foreach (var role in AppRoles.All)
        if (!await roleManager.RoleExistsAsync(role)) await roleManager.CreateAsync(new IdentityRole<int>(role));

    // Keep administrator accounts intact while removing duplicate non-admin accounts by email.
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var adminUsers = await userManager.GetUsersInRoleAsync(AppRoles.Admin);
    var adminIds = adminUsers.Select(user => user.Id).ToHashSet();
    var duplicateEmails = await userManager.Users
        .Where(user => user.NormalizedEmail != null && user.NormalizedEmail != "")
        .GroupBy(user => user.NormalizedEmail!)
        .Where(group => group.Count() > 1)
        .Select(group => group.Key)
        .ToListAsync();

    foreach (var normalizedEmail in duplicateEmails)
    {
        var matches = await userManager.Users
            .Where(user => user.NormalizedEmail == normalizedEmail)
            .OrderBy(user => user.Id)
            .ToListAsync();
        var adminsForEmail = matches.Where(user => adminIds.Contains(user.Id)).ToList();
        var keepIds = adminsForEmail.Count > 0
            ? adminsForEmail.Select(user => user.Id).ToHashSet()
            : matches.Take(1).Select(user => user.Id).ToHashSet();

        foreach (var duplicate in matches.Where(user => !keepIds.Contains(user.Id)))
        {
            try
            {
                var deleted = await userManager.DeleteAsync(duplicate);
                if (!deleted.Succeeded)
                    app.Logger.LogWarning("Could not remove duplicate non-admin account {UserId} for email {Email}: {Errors}", duplicate.Id, normalizedEmail, string.Join("; ", deleted.Errors.Select(error => error.Description)));
            }
            catch (Exception ex)
            {
                app.Logger.LogWarning(ex, "Could not remove duplicate non-admin account {UserId} for email {Email}; it may be referenced by other records.", duplicate.Id, normalizedEmail);
            }
        }
    }
}
app.Run();
