using System.Text.Json;
using SignSakay.Models.ViewModels;
using SignSakay.Services.Signboards;

namespace SignSakay.Services;

/// <summary>Read-only route information for commuters (Routes pages). Reads the in-memory route network,
/// plus the list of data sources kept with the seed data (Data/corridor.json).</summary>
public class RouteCatalog : IRouteCatalog
{
    private readonly IRouteNetwork _network;
    private readonly IWebHostEnvironment _env;

    public RouteCatalog(IRouteNetwork network, IWebHostEnvironment env)
    {
        _network = network;
        _env = env;
    }

    public RoutesIndexViewModel Index()
    {
        var net = _network.Current;
        var (sources, changes) = ReadSources();
        return new RoutesIndexViewModel
        {
            Routes = net.ActiveRoutes.OrderBy(r => r.RouteId).Select(r => Summary(net, r)).ToList(),
            Map = MapBuilder.Build(net, caption: "Tap a route to see its stops and signboards."),
            Sources = sources,
            Changes = changes,
        };
    }

    public RouteDetailsViewModel? Details(string code)
    {
        var net = _network.Current;
        var r = net.ActiveRoutes.FirstOrDefault(x => x.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
        if (r == null) return null;
        return new RouteDetailsViewModel
        {
            Route = Summary(net, r),
            Stops = r.Path.Select(id => net.Stops[id]).ToList(),
            SideRoads = r.Segments.Select(g => $"{net.Stops[g.FromStopId].Name} – {net.Stops[g.ToStopId].Name}: {g.Road}").ToList(),
            Signboards = r.Aliases.Where(a => a.Kind == "TERMINAL").Select(a => a.Text).Distinct().ToList(),
            OtherTexts = r.Aliases.Where(a => a.Kind != "TERMINAL").Select(a => a.Text).Distinct().ToList(),
            CheckedAgainst = (r.Source ?? "").Split("; ", StringSplitOptions.RemoveEmptyEntries).ToList(),
            Map = MapBuilder.Build(net, new[] { new MapBuilder.Highlight(r.Path, r.Color) }, r.Path.First(), r.Path.Last(),
                $"<b>{System.Net.WebUtility.HtmlEncode(r.Name)}</b>"),
        };
    }

    private static RouteSummary Summary(Network net, RouteInfo r) => new(
        r.Code, r.Name, r.LtfrbCode, r.Color, r.EstimatedFare,
        net.Stops[r.Path.First()].Name, r.EndOff ?? net.Stops[r.Path.Last()].Name, r.Path.Count);

    private (List<SourceLink>, List<string>) ReadSources()
    {
        var sources = new List<SourceLink>();
        var changes = new List<string>();
        var path = Path.Combine(_env.ContentRootPath, "Data", "corridor.json");
        if (!File.Exists(path)) return (sources, changes);
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var meta = doc.RootElement.GetProperty("meta");
        if (meta.TryGetProperty("sources", out var src))
            foreach (var x in src.EnumerateArray()) sources.Add(new(x.GetProperty("title").GetString()!, x.GetProperty("url").GetString()!));
        if (meta.TryGetProperty("removed", out var rem))
            foreach (var x in rem.EnumerateArray()) changes.Add($"{x[0].GetString()}: {x[1].GetString()}");
        return (sources, changes);
    }
}
