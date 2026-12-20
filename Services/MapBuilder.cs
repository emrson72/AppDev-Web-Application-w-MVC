using SignSakay.Services.Signboards;

namespace SignSakay.Services;

public record MapStop(int Id, string Name, int X, int Y, bool LabelLeft, bool IsFrom, bool IsTo, string Anchor = "start", int Dx = 13, int Dy = 5);
public record MapEdge(int X1, int Y1, int X2, int Y2, bool OnRoad);
public record MapLine(string Points, string Color, bool Faded, bool Dashed, string Label);

public class MapModel
{
    public List<MapStop> Stops { get; init; } = new();
    public List<MapEdge> Edges { get; init; } = new();
    public List<MapLine> Lines { get; init; } = new();
    public string LrtPoints { get; init; } = "";
    public string Lrt2Points { get; init; } = "";
    public string ViewBox { get; init; } = "0 0 720 660";
    public bool Focused { get; init; }             // zoomed to the trip (fits a phone screen, no scrolling)
    public string? Caption { get; init; }
}

/// <summary>
/// Builds the schematic map (same layout as SignSakay's): Rizal Avenue - Taft runs top to bottom
/// under LRT-1, and the Sta. Mesa branch goes right from Recto / Quiapo.
/// </summary>
public static class MapBuilder
{
    // Where each label goes, so names don't sit on lines or other names.
    private static readonly Dictionary<string, (string anchor, int dx, int dy)> LabelSpots = new()
    {
        ["quiapo"] = ("start", 13, 10), ["lawton"] = ("start", 13, 5), ["malanday"] = ("start", 13, 5),
        ["morayta"] = ("middle", 0, -13), ["legarda"] = ("middle", 0, -13), ["stop-shop"] = ("middle", 0, 25),
        ["v-mapa"] = ("middle", 0, -13), ["cubao"] = ("middle", 0, -13), ["welcome-rotonda"] = ("middle", 0, -13),
        ["san-juan"] = ("middle", 0, 25), ["pasig"] = ("middle", 0, 25),
    };

    private static MapStop Label(StopInfo s, int? from, int? to)
    {
        bool left = s.Group.StartsWith("Rizal") || s.X < 200;
        var (anchor, dx, dy) = LabelSpots.TryGetValue(s.Code, out var spot) ? spot : left ? ("end", -13, 5) : ("start", 13, 5);
        return new MapStop(s.StopId, s.Name, s.X, s.Y, anchor == "end", s.StopId == from, s.StopId == to, anchor, dx, dy);
    }

    public record Highlight(List<int> Path, string Color, bool Faded = false, bool Dashed = false, string Label = "");

    public static MapModel Build(Network net, IEnumerable<Highlight>? highlights = null, int? from = null, int? to = null, string? caption = null)
    {
        var stops = net.ActiveStops.ToList();
        var edges = new Dictionary<(int, int), bool>();
        foreach (var r in net.ActiveRoutes)
            for (int i = 0; i + 1 < r.Path.Count; i++)
            {
                int a = r.Path[i], b = r.Path[i + 1];
                var key = (Math.Min(a, b), Math.Max(a, b));
                bool offRoad = r.Segments.Any(g => (g.FromStopId == a && g.ToStopId == b) || (g.FromStopId == b && g.ToStopId == a));
                edges[key] = edges.GetValueOrDefault(key) || !offRoad;
            }

        var lines = new List<MapLine>();
        int k = 0;
        foreach (var h in highlights ?? Enumerable.Empty<Highlight>())
        {
            int d = (k++ % 3) * 6 - 6;      // small offset so overlapping routes stay visible
            var pts = string.Join(" ", h.Path.Where(net.Stops.ContainsKey).Select(id => $"{net.Stops[id].X + d},{net.Stops[id].Y + d}"));
            lines.Add(new MapLine(pts, h.Color, h.Faded, h.Dashed, h.Label));
        }

        var lrt = stops.Where(s => s.Group.StartsWith("Rizal")).OrderBy(s => s.Y).ToList();
        // LRT-2 runs east from Recto along Legarda, Pureza (Stop n Shop), V. Mapa toward Cubao.
        var lrt2 = new[] { "recto", "legarda", "stop-shop", "v-mapa", "cubao" }
            .Select(c => stops.FirstOrDefault(s => s.Code == c)).Where(s => s != null).Select(s => s!).ToList();

        // Zoom to the trip: the highlighted routes plus the starting point and destination.
        var focus = (highlights ?? Enumerable.Empty<Highlight>()).SelectMany(h => h.Path)
            .Concat(new[] { from, to }.Where(x => x != null).Select(x => x!.Value))
            .Where(net.Stops.ContainsKey).Select(id => net.Stops[id]).ToList();
        var box = focus.Count > 0 ? focus : stops;
        bool zoom = focus.Count > 0;
        int minX = box.Min(s => s.X) - (zoom ? 190 : 105), maxX = box.Max(s => s.X) + (zoom ? 235 : 60),
            minY = box.Min(s => s.Y) - (zoom ? 45 : 30), maxY = box.Max(s => s.Y) + (zoom ? 45 : 35);
        if (focus.Count > 0)
        {
            if (maxX - minX < 460) { int add = (460 - (maxX - minX)) / 2; minX -= add; maxX += add; }
            if (maxY - minY < 300) { int add = (300 - (maxY - minY)) / 2; minY -= add; maxY += add; }
        }
        return new MapModel
        {
            Stops = stops.Select(s => Label(s, from, to)).ToList(),
            Edges = edges.Select(e => new MapEdge(net.Stops[e.Key.Item1].X, net.Stops[e.Key.Item1].Y,
                                                  net.Stops[e.Key.Item2].X, net.Stops[e.Key.Item2].Y, e.Value)).ToList(),
            Lines = lines,
            LrtPoints = string.Join(" ", lrt.Select(s => $"{s.X},{s.Y}")),
            Lrt2Points = lrt2.Count > 1 ? string.Join(" ", lrt2.Select(s => $"{s.X},{s.Y}")) : "",
            ViewBox = $"{minX} {minY} {maxX - minX} {maxY - minY}",
            Focused = focus.Count > 0,
            Caption = caption,
        };
    }
}
