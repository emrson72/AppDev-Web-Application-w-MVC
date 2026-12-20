using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SignSakay.Data;
using SignSakay.Models;
using SignSakay.Models.ViewModels;
using SignSakay.Services;
using SignSakay.Services.Signboards;

namespace SignSakay.Areas.Admin.Controllers;

/// <summary>Routes: name, path (stops in order), off-map terminals, fare, active or not.</summary>
public class RoutesController : AdminControllerBase
{
    private readonly IFareEstimator _fares;

    public RoutesController(AppDbContext db, IRouteNetwork index, IFareEstimator fares) : base(db, index) => _fares = fares;

    public async Task<IActionResult> Index() =>
        View(await Db.Routes.Include(r => r.Aliases).Include(r => r.RouteStops).ThenInclude(rs => rs.Stop)
            .OrderBy(r => r.RouteId).AsNoTracking().ToListAsync());

    public async Task<IActionResult> Details(int id)
    {
        var route = await Db.Routes.Include(r => r.Aliases).Include(r => r.RouteStops).ThenInclude(rs => rs.Stop)
            .AsNoTracking().FirstOrDefaultAsync(r => r.RouteId == id);
        if (route == null) return NotFound();
        var net = RouteNetwork.Current;
        ViewBag.Map = MapBuilder.Build(net, new[] { new MapBuilder.Highlight(route.RouteStops.OrderBy(x => x.SequenceNo).Select(x => x.StopId).ToList(), route.Color) });
        return View(route);
    }

    public async Task<IActionResult> Create()
    {
        await LoadStops();
        return View("Edit", new RouteEditViewModel());
    }

    public async Task<IActionResult> Edit(int id)
    {
        var r = await Db.Routes.Include(x => x.RouteStops).FirstOrDefaultAsync(x => x.RouteId == id);
        if (r == null) return NotFound();
        await LoadStops();
        return View(new RouteEditViewModel
        {
            RouteId = r.RouteId, Code = r.Code, Name = r.Name, LtfrbCode = r.LtfrbCode, Description = r.Description, Color = r.Color,
            EstimatedFare = r.EstimatedFare, StartOff = r.StartOff, EndOff = r.EndOff, RecalculateFare = false,
            Path = r.RouteStops.OrderBy(x => x.SequenceNo).Select(x => x.StopId).ToList(),
        });
    }

    [HttpPost]
    public async Task<IActionResult> Save(RouteEditViewModel vm)
    {
        vm.Path = vm.Path.Where(p => p > 0).ToList();
        vm.Code = vm.Code.Trim().ToUpperInvariant();
        if (vm.Path.Count < 2) ModelState.AddModelError(nameof(vm.Path), "A route needs at least two stops in order.");
        if (vm.Path.Distinct().Count() != vm.Path.Count) ModelState.AddModelError(nameof(vm.Path), "The same stop appears twice.");
        if (await Db.Routes.AnyAsync(r => r.Code == vm.Code && r.RouteId != vm.RouteId))
            ModelState.AddModelError(nameof(vm.Code), $"Route code {vm.Code} is already used.");
        if (!ModelState.IsValid)
        {
            Error("Please fill in all required fields.");
            await LoadStops();
            return View("Edit", vm);
        }

        var route = vm.RouteId == 0 ? new JeepneyRoute { IsActive = false }
            : await Db.Routes.Include(r => r.RouteStops).Include(r => r.Segments).FirstOrDefaultAsync(r => r.RouteId == vm.RouteId);
        if (route == null) return NotFound();
        route.Code = vm.Code; route.Name = vm.Name.Trim(); route.LtfrbCode = Blank(vm.LtfrbCode);
        route.Description = Blank(vm.Description); route.Color = vm.Color;
        route.StartOff = Blank(vm.StartOff); route.EndOff = Blank(vm.EndOff);

        var oldPath = route.RouteStops.OrderBy(x => x.SequenceNo).Select(x => x.StopId).ToList();
        if (!oldPath.SequenceEqual(vm.Path))
        {
            Db.RouteStops.RemoveRange(route.RouteStops);
            route.RouteStops = vm.Path.Select((id, i) => new RouteStop { StopId = id, SequenceNo = i + 1 }).ToList();
            // a side road only makes sense between two stops that are still next to each other
            route.Segments.RemoveAll(g => !Adjacent(vm.Path, g.FromStopId, g.ToStopId));
        }
        if (vm.RecalculateFare || vm.EstimatedFare == null)
        {
            var stops = await Db.Stops.Where(s => vm.Path.Contains(s.StopId)).ToDictionaryAsync(s => s.StopId);
            route.EstimatedFare = _fares.ForKm(_fares.RoadKm(vm.Path.Select(id => ((double)stops[id].Latitude, (double)stops[id].Longitude)).ToList()));
        }
        else route.EstimatedFare = vm.EstimatedFare;
        if (vm.RouteId == 0) Db.Routes.Add(route);
        await Db.SaveChangesAsync();
        await RefreshIndexAsync(vm.RouteId == 0 ? $"Route {route.Code} saved. Add its signboard texts, then activate it." : $"Route {route.Code} saved.");
        return RedirectToAction(nameof(Details), new { id = route.RouteId });
    }

    /// <summary>A route needs at least two stops and one TERMINAL signboard text before it can be activated.</summary>
    [HttpPost]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var route = await Db.Routes.Include(r => r.Aliases).Include(r => r.RouteStops).FirstOrDefaultAsync(r => r.RouteId == id);
        if (route == null) return NotFound();
        if (!route.IsActive && (route.RouteStops.Count < 2 || !route.Aliases.Any(a => a.Kind == "TERMINAL")))
        {
            Error("A route needs at least two stops and one TERMINAL signboard text before it can be activated.");
            return RedirectToAction(nameof(Details), new { id });
        }
        route.IsActive = !route.IsActive;
        await Db.SaveChangesAsync();
        await RefreshIndexAsync($"Route {route.Code} is now {(route.IsActive ? "active" : "inactive")}.");
        return RedirectToAction(nameof(Details), new { id });
    }

    private static bool Adjacent(List<int> path, int a, int b)
    {
        for (int i = 0; i + 1 < path.Count; i++)
            if ((path[i] == a && path[i + 1] == b) || (path[i] == b && path[i + 1] == a)) return true;
        return false;
    }

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private async Task LoadStops() => ViewBag.Stops = await Db.Stops.OrderBy(s => s.StopId).AsNoTracking().ToListAsync();
}
