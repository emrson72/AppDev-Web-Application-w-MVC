using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SignSakay.Models.ViewModels;

namespace SignSakay.Controllers;

/// <summary>Sign-in for administrators only (ASP.NET Core Identity). Commuters never need an account.</summary>
public class AccountController : Controller
{
    private readonly SignInManager<IdentityUser> _signIn;
    public AccountController(SignInManager<IdentityUser> signIn) => _signIn = signIn;

    [HttpGet]
    public IActionResult Login(string? returnUrl) => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var result = await _signIn.PasswordSignInAsync(vm.Email, vm.Password, isPersistent: false, lockoutOnFailure: true);
        if (result.Succeeded)
            return Url.IsLocalUrl(vm.ReturnUrl) ? Redirect(vm.ReturnUrl!) : RedirectToAction("Index", "Dashboard", new { area = "Admin" });
        ModelState.AddModelError("", result.IsLockedOut
            ? "Too many failed attempts. Please wait a few minutes and try again."
            : "Wrong email or password.");
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    public IActionResult AccessDenied() => View();
}
