using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailManagementSystem.Models;
using RetailManagementSystem.Services;
using RetailManagementSystem.ViewModels;

namespace RetailManagementSystem.Controllers;
public class AccountController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn, RoleManager<IdentityRole<int>> roles, EmailSender emailSender, ILogger<AccountController> logger) : Controller
{
    // 6-digit one-time code from Identity's email token provider (time-based, valid for a few minutes).
    private const string OtpPurpose = "EmailOtp";
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
    [AllowAnonymous, HttpGet] public async Task<IActionResult> Login(string? returnUrl = null)
    {
        // Already signed in (e.g. Chrome's "Desktop site" reloads the visit's first address, the sign-in page):
        // send the user on instead of showing the sign-in form again.
        if (SignedInRedirect(returnUrl) is { } go) return go;
        ViewBag.ReturnUrl = returnUrl; ViewBag.HasUsers = await users.Users.AnyAsync(); return View(new LoginVm());
    }

    private IActionResult? SignedInRedirect(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated != true) return null;
        if (Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl!);
        var (c, a) = Landing.For(User);
        return c == "Account" ? null : RedirectToAction(a, c);
    }
    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken] public async Task<IActionResult> Login(LoginVm vm, string? returnUrl = null)
    {
        if (!ModelState.IsValid) { ViewBag.HasUsers = await users.Users.AnyAsync(); return View(vm); }
        var normalizedEmail = users.NormalizeEmail(vm.Email.Trim());
        var matchingEmails = await users.Users
            .Where(candidate => candidate.NormalizedEmail == normalizedEmail)
            .Take(2)
            .ToListAsync();

        ApplicationUser? user = matchingEmails.Count == 1 ? matchingEmails[0] : null;
        if (matchingEmails.Count > 1)
        {
            var passwordMatches = new List<ApplicationUser>();
            foreach (var candidate in matchingEmails)
                if (await users.CheckPasswordAsync(candidate, vm.Password)) passwordMatches.Add(candidate);

            if (passwordMatches.Count == 1) user = passwordMatches[0];
            else
            {
                ModelState.AddModelError("", "More than one account has this email. An administrator must resolve the duplicate accounts before you can sign in.");
                ViewBag.HasUsers = await users.Users.AnyAsync();
                return View(vm);
            }
        }

        // A self-registered account must verify its email before it can sign in.
        if (user != null && !user.EmailConfirmed && !await users.IsLockedOutAsync(user) && await users.CheckPasswordAsync(user, vm.Password))
        {
            await SendOtpAsync(user);
            TempData["Success"] = "Please verify your email first. We sent a new code to " + user.Email + ".";
            return RedirectToAction(nameof(VerifyEmail), new { email = user.Email });
        }

        var result = user == null
            ? Microsoft.AspNetCore.Identity.SignInResult.Failed
            : await signIn.PasswordSignInAsync(user, vm.Password, isPersistent: false, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            if (Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl!);
            var (c, a) = Landing.ForRoles(await users.GetRolesAsync(user!));
            return RedirectToAction(a, c);
        }
        ModelState.AddModelError("", "Invalid email or password, or the account is locked."); ViewBag.HasUsers = await users.Users.AnyAsync(); return View(vm);
    }

    // First account ever created on the website = Admin. Closed as soon as any user exists.
    [AllowAnonymous, HttpGet] public async Task<IActionResult> Register() { if (await users.Users.AnyAsync()) return NotFound(); return View(new RegisterVm()); }
    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken] public async Task<IActionResult> Register(RegisterVm vm)
    {
        if (await users.Users.AnyAsync()) return NotFound();
        if (!ModelState.IsValid) return View(vm);
        var user = new ApplicationUser { FullName = vm.FullName.Trim(), UserName = vm.UserName.Trim(), Email = vm.Email.Trim(), EmailConfirmed = true };
        var created = await users.CreateAsync(user, vm.Password);
        if (!created.Succeeded) { foreach (var error in created.Errors) ModelState.AddModelError("", error.Description); return View(vm); }
        if (!await roles.RoleExistsAsync(AppRoles.Admin)) await roles.CreateAsync(new IdentityRole<int>(AppRoles.Admin));
        await users.AddToRoleAsync(user, AppRoles.Admin);
        await signIn.SignInAsync(user, isPersistent: false);
        return RedirectToAction("Index", "Dashboard");
    }

    // Public self-registration: ALWAYS creates a Client, never anything else.
    [AllowAnonymous, HttpGet] public IActionResult RegisterClient() => SignedInRedirect() ?? View(new RegisterClientVm());
    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken] public async Task<IActionResult> RegisterClient(RegisterClientVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        // The account starts unconfirmed; it can sign in only after entering the code sent to its email.
        var user = new ApplicationUser { FullName = vm.FullName.Trim(), UserName = vm.UserName.Trim(), Email = vm.Email.Trim(), PhoneNumber = vm.Phone.Trim(), Address = vm.Address?.Trim(), EmailConfirmed = false };
        var created = await users.CreateAsync(user, vm.Password);
        if (!created.Succeeded) { foreach (var error in created.Errors) ModelState.AddModelError("", error.Description); return View(vm); }
        if (!await roles.RoleExistsAsync(AppRoles.Client)) await roles.CreateAsync(new IdentityRole<int>(AppRoles.Client));
        await users.AddToRoleAsync(user, AppRoles.Client);
        if (!await SendOtpAsync(user))
            TempData["Error"] = "Your account was created, but the verification email could not be sent. Press \"Send a new code\".";
        else
            TempData["Success"] = $"We sent a 6-digit verification code to {user.Email}.";
        return RedirectToAction(nameof(VerifyEmail), new { email = user.Email });
    }

    // ---- email verification (OTP) ------------------------------------------
    [AllowAnonymous, HttpGet]
    public IActionResult VerifyEmail(string? email)
    {
        if (SignedInRedirect() is { } go) return go;
        ViewBag.Email = email;
        ViewBag.SmtpConfigured = email != null && SmtpConfigured;
        return View();
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyEmail(string email, string code)
    {
        ViewBag.Email = email; ViewBag.SmtpConfigured = SmtpConfigured;
        var user = await FindUnconfirmedAsync(email);
        if (user == null) { ModelState.AddModelError("", "This email is already verified or no account uses it. Try signing in."); return View(); }
        if (await users.IsLockedOutAsync(user)) { ModelState.AddModelError("", "Too many wrong codes. Wait 10 minutes, then request a new code."); return View(); }

        code = new string((code ?? "").Where(char.IsDigit).ToArray());
        if (code.Length != 6 || !await users.VerifyUserTokenAsync(user, TokenOptions.DefaultEmailProvider, OtpPurpose, code))
        {
            await users.AccessFailedAsync(user);   // counts toward the 5-attempt lockout, so the code cannot be guessed
            ModelState.AddModelError("", "The code is wrong or has expired. Check the latest email or request a new code.");
            return View();
        }

        user.EmailConfirmed = true;
        await users.UpdateAsync(user);
        await users.ResetAccessFailedCountAsync(user);
        await users.UpdateSecurityStampAsync(user);   // the used code can never be used again
        await signIn.SignInAsync(user, isPersistent: false);
        TempData["Success"] = "Your email is verified. Welcome!";
        return RedirectToAction("Index", "Store");
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendCode(string email)
    {
        var user = await FindUnconfirmedAsync(email);
        var key = "otp_sent_" + (email ?? "").Trim().ToUpperInvariant();
        if (HttpContext.Session.GetString(key) is { } last && DateTime.UtcNow - new DateTime(long.Parse(last), DateTimeKind.Utc) < ResendCooldown)
            TempData["Error"] = "Please wait a minute before requesting another code.";
        else
        {
            if (user != null && !await users.IsLockedOutAsync(user)) await SendOtpAsync(user);
            HttpContext.Session.SetString(key, DateTime.UtcNow.Ticks.ToString());
            // Same message whether or not the account exists, so emails cannot be probed.
            TempData["Success"] = "If this email belongs to an unverified account, a new code was sent.";
        }
        return RedirectToAction(nameof(VerifyEmail), new { email });
    }

    private bool SmtpConfigured => emailSender.IsConfigured;

    private async Task<ApplicationUser?> FindUnconfirmedAsync(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return null;
        var u = await users.FindByEmailAsync(address.Trim());
        return u is { EmailConfirmed: false } ? u : null;
    }

    private async Task<bool> SendOtpAsync(ApplicationUser user)
    {
        var code = await users.GenerateUserTokenAsync(user, TokenOptions.DefaultEmailProvider, OtpPurpose);
        var html = $"""
            <div style="font-family:Arial,sans-serif;max-width:420px">
              <h2 style="color:#16734b">Verify your email</h2>
              <p>Hi {System.Net.WebUtility.HtmlEncode(user.FullName)}, use this code to finish creating your Market Control account:</p>
              <p style="font-size:30px;font-weight:bold;letter-spacing:8px">{code}</p>
              <p style="color:#718078">The code expires in a few minutes. If you did not create an account, ignore this email.</p>
            </div>
            """;
        try
        {
            await emailSender.SendAsync(user.Email!, "Your verification code: " + code, html, $"Verification code for {user.Email}: {code}");
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not send the verification email to {Email}", user.Email);
            return false;
        }
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken] public async Task<IActionResult> Logout() { await signIn.SignOutAsync(); return RedirectToAction(nameof(Login)); }
    [AllowAnonymous, HttpGet] public IActionResult AccessDenied() => View();
}
