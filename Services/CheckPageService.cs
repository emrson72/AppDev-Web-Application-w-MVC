using SignSakay.Models.Requests;
using SignSakay.Models.ViewModels;
using SignSakay.Services.Signboards;

namespace SignSakay.Services;

/// <summary>
/// Prepares everything the Check view shows: the place lists, the jeepneys that take you there,
/// the answer for the typed signboard, the map and the examples. Keeps CheckController thin.
/// </summary>
public class CheckPageService : ICheckPageService
{
    private readonly IRouteNetwork _network;
    private readonly ITripChecker _checker;

    public CheckPageService(IRouteNetwork network, ITripChecker checker)
    {
        _network = network;
        _checker = checker;
    }

    public CheckViewModel Build(CheckRequest request, bool inputIsValid)
    {
        var net = _network.Current;
        int? from = request.From != null && net.Stops.ContainsKey(request.From.Value) ? request.From : null;
        int? to = request.To != null && net.Stops.ContainsKey(request.To.Value) ? request.To : null;
        bool ready = from != null && to != null && from != to;

        var guide = ready ? _checker.Guide(from!.Value, to!.Value) : new();
        // Only check the signboard when the input passed validation.
        var result = ready && inputIsValid && request.Text != null ? _checker.Check(from!.Value, to!.Value, request.Text) : null;

        var (highlights, caption) = MapFor(net, from, to, ready, guide, result);
        return new CheckViewModel
        {
            StopGroups = net.ActiveStops.OrderBy(s => s.StopId).GroupBy(s => s.Group)
                .OrderBy(g => Array.IndexOf(GroupOrder, g.Key) is var i && i >= 0 ? i : 99).ToList(),
            From = from, To = to, Text = request.Text,
            FromStop = from != null ? net.Stops[from.Value] : null,
            ToStop = to != null ? net.Stops[to.Value] : null,
            Guide = guide, Result = result,
            Map = MapBuilder.Build(net, highlights, from, to, caption),
            Examples = Examples(net),
        };
    }

    /// <summary>Map: the jeepneys that match the signboard, or else the routes that take you there.</summary>
    private static (List<MapBuilder.Highlight>, string) MapFor(Network net, int? from, int? to, bool ready, List<GuideRoute> guide, CheckResult? result)
    {
        var highlights = new List<MapBuilder.Highlight>();
        string caption = ready ? "Routes that take you there." : "Your trip will appear here.";
        if (result != null && result.Trips.Count > 0)
        {
            foreach (var t in result.Trips)
                highlights.Add(new(t.Path, t.Route.Color, Faded: t.Verdict != Verdict.Good, Dashed: t.Verdict == Verdict.Wrong));
            caption = string.Join(" · ", result.Trips.Select(t => $"<b>{System.Net.WebUtility.HtmlEncode(t.Route.Name)}</b> → {System.Net.WebUtility.HtmlEncode(t.Toward)}"))
                      + "<br>Faded or dashed: doesn't take you there.";
        }
        else if (ready)
        {
            foreach (var g in guide)
            {
                var ahead = net.Ahead(g.Route, from!.Value, g.Heading);
                int stop = ahead.IndexOf(to!.Value);
                highlights.Add(new(new List<int> { from.Value }.Concat(stop >= 0 ? ahead.Take(stop + 1) : ahead).ToList(), g.Route.Color));
            }
            if (guide.Count == 0) caption = "No direct jeepney between these two places.";
        }
        return (highlights, caption);
    }

    private static readonly string[] GroupOrder =
        { "Rizal Avenue – Taft (LRT-1)", "Tondo / Divisoria", "Sampaloc / España", "Sta. Mesa", "Ends of the routes" };

    // Example signboards: one for every answer, ready to tap.
    // kase: GREEN, WRONG (wrong side of the road), MISS (doesn't reach your destination), MORE (typing help)
    private static readonly (string kase, string text, string from, string to, string note)[] ExampleData =
    {
        ("GREEN", "PUNTA", "quiapo", "stop-shop", "one jeepney, goes there"),
        ("GREEN", "STA. MESA", "quiapo", "stop-shop", "any of 3 jeepneys works"),
        ("GREEN", "STOP N SHOP", "quiapo", "stop-shop", "the Bacood jeepney passes it"),
        ("GREEN", "PIER", "monumento", "lawton", "Malanday – Pier South"),
        ("GREEN", "PRITIL", "divisoria", "pritil", "Velasquez, Navotas or Sangandaan"),
        ("GREEN", "P. GUEVARRA", "pritil", "tayuman", "the Tayuman St. jeepney"),
        ("GREEN", "SM CITY HALL", "quiapo", "sm-manila", "Quiapo – Lawton / Kalaw"),
        ("GREEN", "MCU", "divisoria", "monumento", "via Abad Santos"),
        ("GREEN", "BANGKUSAY", "divisoria", "velasquez", "loads near Jollibee Ilaya"),
        ("GREEN", "SANGANDAAN", "divisoria", "pritil", "loads near Dragon 8"),
        ("GREEN", "PEDRO GIL", "sm-manila", "pedro-gil", "via L. Guinto"),
        ("WRONG", "PUNTA", "stop-shop", "quiapo", "going away from Quiapo"),
        ("WRONG", "BACLARAN", "quiapo", "monumento", "going away from Monumento"),
        ("WRONG", "STOP N SHOP", "stop-shop", "quiapo", "heading to Bacood"),
        ("MISS", "SAN JUAN", "recto", "lawton", "turns off toward San Juan"),
        ("MISS", "NAVOTAS", "divisoria", "velasquez", "turns off at Pritil"),
        ("MISS", "LIBERTAD", "vito-cruz", "pasay-rotonda", "ends before EDSA"),
        ("MISS", "STA. MESA", "recto", "san-juan", "only 1 of 4 goes there"),
        ("MISS", "DIVISORIA", "baclaran", "vito-cruz", "the Mabini one skips Taft"),
        ("MISS", "LAWTON", "quiapo", "kalaw", "the Pier one turns off"),
        ("MORE", "BACLARAN - DIVISORIA VIA MABINI", "baclaran", "lawton", "the full signboard text"),
        ("MORE", "PUNTA - QIAPO", "stop-shop", "quiapo", "typo: Check the spelling"),
        ("MORE", "MCO", "vito-cruz", "monumento", "Did you mean MCU?"),
        ("MORE", "  cubao!! ", "recto", "stop-shop", "messy typing still works"),
    };


    private static List<Example> Examples(Network net)
    {
        var byCode = net.Stops.Values.ToDictionary(s => s.Code);
        return ExampleData.Where(e => byCode.ContainsKey(e.from) && byCode.ContainsKey(e.to))
            .Select(e => new Example(e.kase, e.text, byCode[e.from].StopId, byCode[e.to].StopId, byCode[e.from].Name, byCode[e.to].Name, e.note))
            .ToList();
    }
}
