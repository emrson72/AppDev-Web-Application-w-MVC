using Microsoft.AspNetCore.Mvc;
using SignSakay.Models.Requests;
using SignSakay.Services;

namespace SignSakay.Controllers;

/// <summary>
/// The commuter's check, on one page: starting point → destination → "look for these signboards"
/// → type the signboard → GREEN / RED, with the trip and the map. No login is needed.
/// The controller only binds and validates the request, then hands the work to services.
/// </summary>
public class CheckController : Controller
{
    private readonly ICheckPageService _page;
    private readonly ITripChecker _checker;

    public CheckController(ICheckPageService page, ITripChecker checker)
    {
        _page = page;
        _checker = checker;
    }

    // GET /Check?from=12&to=7&text=PUNTA
    [HttpGet]
    public IActionResult Index([FromQuery] CheckRequest request)
    {
        var model = _page.Build(request, ModelState.IsValid);
        return View(model);
    }

    // POST /Check/Locate  { "lat": 14.6, "lng": 121.0 }  → the nearest place (JSON). The position is not stored.
    [HttpPost, IgnoreAntiforgeryToken]
    public IActionResult Locate([FromBody] Coordinates? c)
    {
        if (c == null || Math.Abs(c.Lat) > 90 || Math.Abs(c.Lng) > 180) return BadRequest();
        var stop = _checker.Nearest(c.Lat, c.Lng);
        return Json(stop == null
            ? new { found = false, id = 0, name = "", message = "We could not find a place near you. Please choose your starting point from the list." }
            : new { found = true, id = stop.StopId, name = stop.Name, message = "" });
    }

    public record Coordinates(double Lat, double Lng);
}
