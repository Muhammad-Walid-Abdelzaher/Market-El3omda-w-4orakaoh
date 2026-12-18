using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using RetailManagementSystem.Models;

namespace RetailManagementSystem.Services;

/// <summary>Adds the user's branch to the sign-in cookie so every request knows its branch without a DB hit.</summary>
public class AppClaimsFactory(UserManager<ApplicationUser> users, RoleManager<IdentityRole<int>> roles, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole<int>>(users, roles, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        if (user.BranchId.HasValue) identity.AddClaim(new Claim(BranchContext.ClaimType, user.BranchId.Value.ToString()));
        return identity;
    }
}
