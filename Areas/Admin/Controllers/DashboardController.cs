using SignSakay.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SignSakay.Data;
using SignSakay.Services.Signboards;

namespace SignSakay.Areas.Admin.Controllers;

public class DashboardController : AdminControllerBase
{
    public DashboardController(AppDbContext db, IRouteNetwork index) : base(db, index) { }

    public async Task<IActionResult> Index()
    {
        ViewBag.Routes = await Db.Routes.CountAsync(r => r.IsActive);
        ViewBag.RoutesInactive = await Db.Routes.CountAsync(r => !r.IsActive);
        ViewBag.Stops = await Db.Stops.CountAsync(s => s.IsActive);
        ViewBag.Aliases = await Db.SignboardAliases.CountAsync();
        ViewBag.Landmarks = await Db.Landmarks.CountAsync();
        ViewBag.BuiltAt = RouteNetwork.Current.BuiltAt;
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Refresh()
    {
        await RefreshIndexAsync("The route data was reloaded.");
        return RedirectToAction(nameof(Index));
    }
}
