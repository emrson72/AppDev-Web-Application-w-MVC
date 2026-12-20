using SignSakay.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SignSakay.Data;
using SignSakay.Models;
using SignSakay.Services.Signboards;
using SignSakay.Services.Matching;

namespace SignSakay.Areas.Admin.Controllers;

/// <summary>Signboard texts of a route, and which way the jeepney must be heading to show them.</summary>
public class AliasesController : AdminControllerBase
{
    public AliasesController(AppDbContext db, IRouteNetwork index) : base(db, index) { }

    public async Task<IActionResult> Create(int routeId)
    {
        var route = await Db.Routes.Include(r => r.RouteStops).ThenInclude(x => x.Stop).FirstOrDefaultAsync(r => r.RouteId == routeId);
        if (route == null) return NotFound();
        ViewBag.Route = route;
        return View("Edit", new SignboardAlias { RouteId = routeId });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var alias = await Db.SignboardAliases.FindAsync(id);
        if (alias == null) return NotFound();
        ViewBag.Route = await Db.Routes.Include(r => r.RouteStops).ThenInclude(x => x.Stop).FirstAsync(r => r.RouteId == alias.RouteId);
        return View(alias);
    }

    [HttpPost]
    public async Task<IActionResult> Save(SignboardAlias input)
    {
        var route = await Db.Routes.Include(r => r.RouteStops).ThenInclude(x => x.Stop).FirstOrDefaultAsync(r => r.RouteId == input.RouteId);
        if (route == null) return NotFound();
        input.NormalizedText = TextNormalizer.Normalize(input.AliasText);      // generated on every save
        ModelState.Remove(nameof(SignboardAlias.NormalizedText));
        ModelState.Remove(nameof(SignboardAlias.Route));
        if (!TextNormalizer.IsReadable(input.NormalizedText))
            ModelState.AddModelError(nameof(input.AliasText), "Please enter the words shown on the signboard.");
        if (!Kinds.Directions.Contains(input.Direction)) ModelState.AddModelError(nameof(input.Direction), "Choose BOTH, FWD or BWD.");
        if (!Kinds.All.Contains(input.Kind)) ModelState.AddModelError(nameof(input.Kind), "Choose a kind.");
        var clash = await Db.SignboardAliases.FirstOrDefaultAsync(a => a.RouteId == input.RouteId && a.NormalizedText == input.NormalizedText
            && a.AliasId != input.AliasId && (a.Direction == input.Direction || a.Direction == "BOTH" || input.Direction == "BOTH"));
        if (clash != null)
            ModelState.AddModelError(nameof(input.AliasText), $"{route.Code} already has this signboard text (\"{clash.AliasText}\").");
        if (!ModelState.IsValid)
        {
            ViewBag.Route = route;
            return View("Edit", input);
        }
        if (input.AliasId == 0) Db.SignboardAliases.Add(input); else Db.SignboardAliases.Update(input);
        await Db.SaveChangesAsync();
        await RefreshIndexAsync($"\"{input.AliasText}\" saved for {route.Code}. The route data was reloaded.");
        return RedirectToAction("Details", "Routes", new { id = input.RouteId });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var alias = await Db.SignboardAliases.Include(a => a.Route).FirstOrDefaultAsync(a => a.AliasId == id);
        if (alias == null) return NotFound();
        Db.SignboardAliases.Remove(alias);
        await Db.SaveChangesAsync();
        await RefreshIndexAsync($"\"{alias.AliasText}\" removed from {alias.Route!.Code}.");
        return RedirectToAction("Details", "Routes", new { id = alias.RouteId });
    }
}
