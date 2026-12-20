using SignSakay.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SignSakay.Data;
using SignSakay.Models.ViewModels;
using SignSakay.Services.Signboards;

namespace SignSakay.Areas.Admin.Controllers;

/// <summary>Admin accounts (FSD Table 6). Passwords are hashed by ASP.NET Core Identity.</summary>
public class AccountsController : AdminControllerBase
{
    private readonly UserManager<IdentityUser> _users;

    public AccountsController(AppDbContext db, IRouteNetwork index, UserManager<IdentityUser> users) : base(db, index)
        => _users = users;

    public IActionResult Index()
    {
        ViewBag.Users = _users.Users.OrderBy(u => u.Email).ToList();
        return View(new AccountCreateViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Create(AccountCreateViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var result = await _users.CreateAsync(new IdentityUser { UserName = vm.Email, Email = vm.Email, EmailConfirmed = true }, vm.Password);
            if (result.Succeeded)
            {
                TempData["Flash"] = $"Admin account {vm.Email} created.";
                return RedirectToAction(nameof(Index));
            }
            foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
        }
        ViewBag.Users = _users.Users.OrderBy(u => u.Email).ToList();
        return View("Index", vm);
    }

    public IActionResult Password() => View(new ChangePasswordViewModel());

    [HttpPost]
    public async Task<IActionResult> Password(ChangePasswordViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var user = await _users.GetUserAsync(User);
        if (user == null) return Challenge();
        var result = await _users.ChangePasswordAsync(user, vm.Current, vm.New);
        if (result.Succeeded)
        {
            TempData["Flash"] = "Your password was changed.";
            return RedirectToAction("Index", "Dashboard");
        }
        foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
        return View(vm);
    }
}
