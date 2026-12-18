using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace RetailManagementSystem.Services;

/// <summary>
/// Single place that answers "which branch's data may this request see?".
/// - Manager / Employee / Cashier / Delivery: always their own branch (from the branch_id claim).
///   A branch-bound user with no branch gets -1, which matches no rows (fail closed).
/// - Admin: the branch picked in the top bar (cookie), or null = all branches.
/// </summary>
public class BranchContext(IHttpContextAccessor accessor)
{
    public const string ClaimType = "branch_id";
    public const string AdminScopeCookie = "admin_branch_scope";

    private ClaimsPrincipal User => accessor.HttpContext?.User ?? new ClaimsPrincipal();

    public bool IsAdmin => User.IsInRole(AppRoles.Admin);

    public int? UserBranchId => int.TryParse(User.FindFirstValue(ClaimType), out var id) ? id : null;

    /// <summary>null means "all branches" and is only ever returned for an Admin.</summary>
    public int? ScopeBranchId
    {
        get
        {
            if (!IsAdmin) return UserBranchId ?? -1;
            var raw = accessor.HttpContext?.Request.Cookies[AdminScopeCookie];
            return int.TryParse(raw, out var id) && id > 0 ? id : null;
        }
    }

    /// <summary>Branch to stamp on new rows created by a branch-bound user.</summary>
    public int RequireUserBranchId() =>
        UserBranchId ?? throw new InvalidOperationException("Your account is not assigned to a branch. Ask your manager/admin.");
}
