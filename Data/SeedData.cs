using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SignSakay.Models;
using SignSakay.Services;
using SignSakay.Services.Matching;

namespace SignSakay.Data;

/// <summary>
/// First run: loads SignSakay's data (Data/corridor.json: 23 places, 17 routes, 80 signboard texts)
/// and creates the first administrator account.
/// </summary>
public static class SeedData
{
    // Approximate real-world coordinates (for "use my location" and fare estimates). Admins can correct them.
    public static readonly Dictionary<string, (decimal lat, decimal lng)> Coordinates = new()
    {
        ["monumento"] = (14.6573m, 120.9838m), ["fifth-avenue"] = (14.6444m, 120.9836m), ["blumentritt"] = (14.6228m, 120.9829m),
        ["tayuman"] = (14.6168m, 120.9826m), ["recto"] = (14.6035m, 120.9835m), ["quiapo"] = (14.5988m, 120.9840m),
        ["lawton"] = (14.5935m, 120.9806m), ["sm-manila"] = (14.5900m, 120.9830m), ["un-avenue"] = (14.5826m, 120.9846m),
        ["pedro-gil"] = (14.5765m, 120.9881m), ["vito-cruz"] = (14.5634m, 120.9949m), ["buendia"] = (14.5543m, 120.9971m),
        ["libertad"] = (14.5477m, 120.9985m), ["pasay-rotonda"] = (14.5377m, 121.0010m), ["baclaran"] = (14.5343m, 120.9983m),
        ["divisoria"] = (14.6040m, 120.9730m), ["legarda"] = (14.6009m, 120.9926m), ["stop-shop"] = (14.6025m, 121.0118m),
        ["v-mapa"] = (14.6040m, 121.0170m), ["punta"] = (14.5832m, 121.0175m), ["san-juan"] = (14.6020m, 121.0300m),
        ["cubao"] = (14.6194m, 121.0530m), ["pasig"] = (14.5764m, 121.0851m),
    };

    public static async Task RunAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var config = services.GetRequiredService<IConfiguration>();
        var fares = services.GetRequiredService<IFareEstimator>();
        var log = services.GetRequiredService<ILoggerFactory>().CreateLogger("Seed");

        await SeedAdminAsync(services.GetRequiredService<UserManager<IdentityUser>>(), config, log);
        if (await db.Routes.AnyAsync()) return;

        var path = Path.Combine(AppContext.BaseDirectory, "Data", "corridor.json");
        if (!File.Exists(path)) path = Path.Combine(Directory.GetCurrentDirectory(), "Data", "corridor.json");
        using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(path));
        var root = doc.RootElement;

        var stops = new Dictionary<string, Stop>();
        foreach (var s in root.GetProperty("stops").EnumerateArray())
        {
            var code = s.GetProperty("id").GetString()!;
            var (lat, lng) = s.TryGetProperty("lat", out var la) && s.TryGetProperty("lng", out var ln)
                ? (la.GetDecimal(), ln.GetDecimal()) : Coordinates.GetValueOrDefault(code, (14.6m, 121.0m));
            var stop = new Stop
            {
                Code = code, Name = s.GetProperty("name").GetString()!, GroupName = s.GetProperty("group").GetString()!,
                Area = Str(s, "area"), MapX = s.GetProperty("x").GetInt32(), MapY = s.GetProperty("y").GetInt32(),
                Latitude = lat, Longitude = lng,
            };
            foreach (var lm in s.GetProperty("landmarks").EnumerateArray())
                stop.Landmarks.Add(new Landmark { Name = lm[0].GetString()!, Type = lm[1].GetString()!, WalkMinutes = lm[2].GetInt32() });
            db.Stops.Add(stop);
            stops[code] = stop;
        }
        await db.SaveChangesAsync();

        foreach (var r in root.GetProperty("routes").EnumerateArray())
        {
            var pathIds = r.GetProperty("path").EnumerateArray().Select(p => stops[p.GetString()!]).ToList();
            var route = new JeepneyRoute
            {
                Code = r.GetProperty("id").GetString()!, Name = r.GetProperty("name").GetString()!,
                LtfrbCode = Str(r, "code") is { Length: > 1 } c ? c : null, Description = Str(r, "description"),
                Color = Str(r, "color") ?? "#ff2dc2", Source = Str(r, "source"),
                StartOff = Str(r, "start_off"), EndOff = Str(r, "end_off"),
                EstimatedFare = fares.ForKm(fares.RoadKm(pathIds.Select(s => ((double)s.Latitude, (double)s.Longitude)).ToList())),
            };
            for (int i = 0; i < pathIds.Count; i++)
                route.RouteStops.Add(new RouteStop { StopId = pathIds[i].StopId, SequenceNo = i + 1 });
            foreach (var g in r.GetProperty("segments").EnumerateArray())
                route.Segments.Add(new RouteSegment { FromStopId = stops[g[0].GetString()!].StopId, ToStopId = stops[g[1].GetString()!].StopId, Road = g[2].GetString()! });

            var seen = new HashSet<(string, string)>();
            foreach (var al in r.GetProperty("aliases").EnumerateArray())
            {
                string text = al[0].GetString()!, direction = al[1].GetString()!, kind = al[2].GetString()!;
                var normalized = TextNormalizer.Normalize(text);
                if (!seen.Add((normalized, direction)))
                {
                    log.LogInformation("Skipped {Text} on {Route}: same as another signboard text after normalizing", text, route.Code);
                    continue;
                }
                route.Aliases.Add(new SignboardAlias { AliasText = text, NormalizedText = normalized, Direction = direction, Kind = kind });
            }
            db.Routes.Add(route);
        }
        await db.SaveChangesAsync();
        log.LogInformation("Loaded SignSakay data: {Stops} places, {Routes} routes", stops.Count, await db.Routes.CountAsync());
    }

    private static async Task SeedAdminAsync(UserManager<IdentityUser> users, IConfiguration config, ILogger log)
    {
        if (users.Users.Any()) return;
        var email = config["SeedAdmin:Email"] ?? "admin@signsakay.local";
        var result = await users.CreateAsync(new IdentityUser { UserName = email, Email = email, EmailConfirmed = true },
                                             config["SeedAdmin:Password"] ?? "SignSakay#2026");
        if (!result.Succeeded) log.LogWarning("Could not create the first admin: {E}", string.Join("; ", result.Errors.Select(e => e.Description)));
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
