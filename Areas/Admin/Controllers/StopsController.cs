using SignSakay.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SignSakay.Data;
using SignSakay.Models;
using SignSakay.Services.Signboards;
using SignSakay.Services.Matching;

namespace SignSakay.Areas.Admin.Controllers;

/// <summary>Stops (places), their map position, GPS coordinates and landmarks. Deactivated, never deleted.</summary>
public class StopsController : AdminControllerBase
{
    public StopsController(AppDbContext db, IRouteNetwork index) : base(db, index) { }

    public async Task<IActionResult> Index() =>
        View(await Db.Stops.Include(s => s.Landmarks).OrderBy(s => s.StopId).AsNoTracking().ToListAsync());

    public IActionResult Create() => View("Edit", new Stop { MapX = 400, MapY = 400, Latitude = 14.6m, Longitude = 121.0m });

    public async Task<IActionResult> Edit(int id)
    {
        var stop = await Db.Stops.Include(s => s.Landmarks).FirstOrDefaultAsync(s => s.StopId == id);
        return stop == null ? NotFound() : View(stop);
    }

    [HttpPost]
    public async Task<IActionResult> Save(Stop input)
    {
        input.Code = string.IsNullOrWhiteSpace(input.Code)
            ? string.Join('-', TextNormalizer.Normalize(input.Name).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w != "-"))
            : input.Code.Trim().ToLowerInvariant();
        ModelState.Remove(nameof(Stop.Code));
        if (await Db.Stops.AnyAsync(s => s.Code == input.Code && s.StopId != input.StopId))
            ModelState.AddModelError(nameof(input.Name), "A stop with this name already exists.");
        if (!ModelState.IsValid) return View("Edit", input);

        if (input.StopId == 0) Db.Stops.Add(input);
        else
        {
            var s = await Db.Stops.FindAsync(input.StopId);
            if (s == null) return NotFound();
            s.Name = input.Name; s.GroupName = input.GroupName; s.Area = input.Area; s.MapX = input.MapX; s.MapY = input.MapY;
            s.Latitude = input.Latitude; s.Longitude = input.Longitude; s.IsActive = input.IsActive;
        }
        await Db.SaveChangesAsync();
        await RefreshIndexAsync($"Stop {input.Name} saved.");
        return RedirectToAction(nameof(Edit), new { id = input.StopId });
    }

    [HttpPost]
    public async Task<IActionResult> AddLandmark(int stopId, string name, int walkMinutes)
    {
        if (string.IsNullOrWhiteSpace(name)) Error("Please enter the landmark name.");
        else
        {
            Db.Landmarks.Add(new Landmark { StopId = stopId, Name = name.Trim(), WalkMinutes = Math.Clamp(walkMinutes, 0, 60) });
            await Db.SaveChangesAsync();
            await RefreshIndexAsync($"Landmark {name.Trim()} added.");
        }
        return RedirectToAction(nameof(Edit), new { id = stopId });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteLandmark(int id)
    {
        var lm = await Db.Landmarks.FindAsync(id);
        if (lm == null) return NotFound();
        Db.Landmarks.Remove(lm);
        await Db.SaveChangesAsync();
        await RefreshIndexAsync($"Landmark {lm.Name} removed.");
        return RedirectToAction(nameof(Edit), new { id = lm.StopId });
    }
}
