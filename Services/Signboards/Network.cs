using SignSakay.Services;
using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using SignSakay.Data;
using SignSakay.Services.Matching;

namespace SignSakay.Services.Signboards;

public record LandmarkInfo(string Name, string Type, int WalkMinutes);
public record StopInfo(int StopId, string Code, string Name, string Group, int X, int Y, double Lat, double Lng,
                       bool IsActive, List<LandmarkInfo> Landmarks);
public record SegmentInfo(int FromStopId, int ToStopId, string Road);
public record AliasInfo(int AliasId, int RouteId, string Text, string Normalized, string Kind, string Direction);
public record RouteInfo(int RouteId, string Code, string Name, string? LtfrbCode, string Color, string? Source,
                        List<int> Path, string? StartOff, string? EndOff, decimal? EstimatedFare, bool IsActive,
                        List<SegmentInfo> Segments, List<AliasInfo> Aliases);

/// <summary>
/// The route network kept in memory, so checking a signboard never waits for the database.
/// It also caches one signboard matcher per stop. Rebuilt after every admin change.
/// </summary>
public class Network
{
    public Dictionary<int, StopInfo> Stops { get; }
    public Dictionary<int, RouteInfo> Routes { get; }
    public DateTime BuiltAt { get; } = DateTime.UtcNow;
    private readonly ConcurrentDictionary<int, (SignboardMatcher machine, List<Pattern> rows)> _machines = new();

    public Network(IEnumerable<StopInfo> stops, IEnumerable<RouteInfo> routes)
    {
        Stops = stops.ToDictionary(s => s.StopId);
        Routes = routes.ToDictionary(r => r.RouteId);
    }

    public IEnumerable<StopInfo> ActiveStops => Stops.Values.Where(s => s.IsActive);
    public IEnumerable<RouteInfo> ActiveRoutes => Routes.Values.Where(r => r.IsActive && r.Path.Count >= 2);

    /// <summary>The place (or off-map terminal) a jeepney heading this way is going to.</summary>
    public string Toward(RouteInfo r, string heading) => heading == "FWD"
        ? r.EndOff ?? Stops[r.Path[^1]].Name
        : r.StartOff ?? Stops[r.Path[0]].Name;

    /// <summary>The stops the route still visits after this stop, in this heading.</summary>
    public List<int> Ahead(RouteInfo r, int stopId, string heading)
    {
        var path = heading == "FWD" ? r.Path : Enumerable.Reverse(r.Path).ToList();
        int i = path.IndexOf(stopId);
        return i < 0 ? new() : path.Skip(i + 1).ToList();
    }

    /// <summary>
    /// The signboard dictionary of one stop (SignSakay's SQL query, step 3 of the methodology):
    /// every text of every route that passes the stop AND still goes somewhere from it, labelled with the heading.
    /// </summary>
    public List<Pattern> DictionaryFor(int stopId)
    {
        var rows = new List<Pattern>();
        foreach (var r in ActiveRoutes)
        {
            int i = r.Path.IndexOf(stopId);
            if (i < 0) continue;
            foreach (var heading in new[] { "FWD", "BWD" })
            {
                bool goesOn = heading == "FWD" ? i < r.Path.Count - 1 || r.EndOff != null : i > 0 || r.StartOff != null;
                if (!goesOn) continue;
                foreach (var a in r.Aliases.Where(a => a.Direction == "BOTH" || a.Direction == heading))
                {
                    if (!LandmarkStillAhead(r, a, i, heading)) continue;
                    rows.Add(new Pattern { RouteId = r.RouteId, RouteCode = r.Code, Heading = heading, Toward = Toward(r, heading),
                                           Alias = a.Text, Text = $" {a.Normalized} " });
                }
            }
        }
        return rows;
    }

    /// <summary>
    /// A LANDMARK text that names a place on the route ("LAWTON", "CITY HALL", "QUIAPO") is only on the signboard
    /// until the jeepney gets there: once it has passed that place, the text no longer describes where it is going.
    /// </summary>
    private bool LandmarkStillAhead(RouteInfo r, AliasInfo a, int at, string heading)
    {
        if (a.Kind != "LANDMARK") return true;
        var words = Words(a.Normalized);
        if (words.Count == 0) return true;
        for (int k = 0; k < r.Path.Count; k++)
        {
            if (!Stops.TryGetValue(r.Path[k], out var s)) continue;
            // The text names this place, or one of its landmarks ("SM SAN LAZARO" ⊂ "SM City San Lazaro").
            bool names = words.IsSubsetOf(Words(TextNormalizer.Normalize(s.Name)))
                         || s.Landmarks.Any(l => words.IsSubsetOf(Words(TextNormalizer.Normalize(l.Name))));
            if (names) return heading == "FWD" ? k >= at : k <= at;
        }
        return true;   // a landmark that is not one of the route's places (e.g. a church or a school)
    }

    private static HashSet<string> Words(string normalized) =>
        normalized.Split(new[] { ' ', '-', '/' }, StringSplitOptions.RemoveEmptyEntries).ToHashSet();

    /// <summary>Compile once per stop, then reuse.</summary>
    public (SignboardMatcher machine, List<Pattern> rows) MatcherFor(int stopId) =>
        _machines.GetOrAdd(stopId, id =>
        {
            var rows = DictionaryFor(id);
            return (SignboardMatcher.Compile(rows), rows);
        });
}

/// <summary>Holds the current Network; swapped in one step after admin changes (no half-updated data).</summary>
public class NetworkIndex : IRouteNetwork
{
    private volatile Network _current = new(Array.Empty<StopInfo>(), Array.Empty<RouteInfo>());
    public Network Current => _current;
    public void Set(Network n) => _current = n;

    public async Task RefreshAsync(AppDbContext db)
    {
        var stops = await db.Stops.AsNoTracking().Include(s => s.Landmarks).ToListAsync();
        var routes = await db.Routes.AsNoTracking().Include(r => r.RouteStops).Include(r => r.Segments).Include(r => r.Aliases).ToListAsync();
        Set(new Network(
            stops.Select(s => new StopInfo(s.StopId, s.Code, s.Name, s.GroupName, s.MapX, s.MapY, (double)s.Latitude, (double)s.Longitude,
                s.IsActive, s.Landmarks.OrderBy(l => l.WalkMinutes).Select(l => new LandmarkInfo(l.Name, l.Type, l.WalkMinutes)).ToList())),
            routes.Select(r => new RouteInfo(r.RouteId, r.Code, r.Name, r.LtfrbCode, r.Color, r.Source,
                r.RouteStops.OrderBy(x => x.SequenceNo).Select(x => x.StopId).Where(id => stops.Any(s => s.StopId == id && s.IsActive)).ToList(),
                r.StartOff, r.EndOff, r.EstimatedFare, r.IsActive,
                r.Segments.Select(g => new SegmentInfo(g.FromStopId, g.ToStopId, g.Road)).ToList(),
                r.Aliases.Select(a => new AliasInfo(a.AliasId, a.RouteId, a.AliasText, a.NormalizedText, a.Kind, a.Direction)).ToList()))));
    }
}
