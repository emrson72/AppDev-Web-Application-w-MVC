using SignSakay.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SignSakay.Data;
using SignSakay.Services.Signboards;

namespace SignSakay.Areas.Admin.Controllers;

/// <summary>Every admin page requires a signed-in administrator (FSD AC-013).</summary>
[Area("Admin"), Authorize, AutoValidateAntiforgeryToken]
public abstract class AdminControllerBase : Controller
{
    protected readonly AppDbContext Db;
    protected readonly IRouteNetwork RouteNetwork;

    protected AdminControllerBase(AppDbContext db, IRouteNetwork index)
    {
        Db = db;
        RouteNetwork = index;
    }

    /// <summary>Rebuild the in-memory route network after the route data changed.</summary>
    protected async Task RefreshIndexAsync(string message)
    {
        await RouteNetwork.RefreshAsync(Db);
        TempData["Flash"] = message;
    }

    protected void Error(string message) => TempData["FlashError"] = message;
}
