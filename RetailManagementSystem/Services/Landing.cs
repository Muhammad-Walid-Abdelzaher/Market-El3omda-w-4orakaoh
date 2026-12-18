namespace RetailManagementSystem.Services;

/// <summary>Where each role lands after login (and when it opens "/").</summary>
public static class Landing
{
    public static (string Controller, string Action) For(System.Security.Claims.ClaimsPrincipal user)
    {
        if (user.IsInRole(AppRoles.Admin) || user.IsInRole(AppRoles.Manager)) return ("Dashboard", "Index");
        if (user.IsInRole(AppRoles.Cashier)) return ("Pos", "Index");
        if (user.IsInRole(AppRoles.Employee)) return ("Tasks", "Index");
        if (user.IsInRole(AppRoles.Delivery)) return ("Delivery", "Index");
        if (user.IsInRole(AppRoles.Client)) return ("Store", "Index");
        return ("Account", "Login");
    }
    public static (string Controller, string Action) ForRoles(IEnumerable<string> roles)
    {
        var r = roles.ToHashSet();
        if (r.Contains(AppRoles.Admin) || r.Contains(AppRoles.Manager)) return ("Dashboard", "Index");
        if (r.Contains(AppRoles.Cashier)) return ("Pos", "Index");
        if (r.Contains(AppRoles.Employee)) return ("Tasks", "Index");
        if (r.Contains(AppRoles.Delivery)) return ("Delivery", "Index");
        if (r.Contains(AppRoles.Client)) return ("Store", "Index");
        return ("Account", "Login");
    }
}
