using SignSakay.Services;
using Microsoft.Extensions.Options;
using SignSakay.Services.Matching;

namespace SignSakay.Services.Signboards;

public enum Verdict { Good, Wrong, Miss }   // gets you there / heading away / goes that way but never arrives

public class Leg
{
    public string Type { get; init; } = "stop";        // stop / road / off
    public string Name { get; init; } = "";
    public int? StopId { get; init; }
    public List<LandmarkInfo> Landmarks { get; init; } = new();
}

public class Trip
{
    public required RouteInfo Route { get; init; }
    public required string Heading { get; init; }
    public required string Toward { get; init; }
    public required Verdict Verdict { get; init; }
    public List<Leg> Legs { get; init; } = new();
    public List<int> Path { get; init; } = new();       // from the starting point onward (for the map)
    public decimal? FareMin { get; init; }
    public decimal? Fare { get; init; }
}

public class Suggestion
{
    public required string Text { get; init; }
    public required List<string> Routes { get; init; }
    public double Score { get; init; }
}

public class CheckResult
{
    public int From { get; init; }
    public int To { get; init; }
    public string Input { get; init; } = "";
    public string Normalized { get; set; } = "";
    public string MachineInput { get; set; } = "";
    public bool Accepted { get; set; }                   // GREEN
    public string Reason { get; set; } = "";             // TAKES_YOU_THERE, WRONG_DIRECTION, MISSES_DESTINATION, NO_MATCH, CHECK_SPELLING, EMPTY_INPUT
    public int? Case { get; set; }                     // 1 GREEN, 2 wrong side of the road, 3 doesn't reach
    public bool SomeReach { get; set; }                // RED, but some jeepneys with this signboard do take you there
    public List<Trip> Trips { get; set; } = new();
    public List<Suggestion> Suggestions { get; set; } = new();
    public List<string> Unrecognised { get; set; } = new();
    // details of the match (kept for the unit tests)
    public List<Step> Steps { get; set; } = new();
    public List<Emission> Maximal { get; set; } = new();
    public List<Emission> Dropped { get; set; } = new();
    public int States { get; set; }
    public int PatternCount { get; set; }
    public double Ms { get; set; }
}

public class GuideRoute
{
    public required RouteInfo Route { get; init; }
    public required string Heading { get; init; }
    public required string Toward { get; init; }
    public List<(string text, bool unique)> Signboards { get; } = new();
}

/// <summary>
/// The commuter's check, as in SignSakay's services.py (the paper's Figure 1 pipeline):
///   normalize -> per-stop signboard matcher -> longest matches -> route tracing -> three answers.
///   GREEN  every jeepney that could show this signboard here takes you to your destination
///   RED    wrong side of the road: every one is going the other way
///   RED    doesn't reach your destination: it ends, turns off or skips it (or only some of them go there)
/// </summary>
public class TripChecker : ITripChecker
{
    private readonly IRouteNetwork _index;
    private readonly IFareEstimator _fares;
    private readonly MatchingOptions _opt;

    public TripChecker(IRouteNetwork index, IFareEstimator fares, IOptions<MatchingOptions> opt)
    {
        _index = index;
        _fares = fares;
        _opt = opt.Value;
    }

    private Network Net => _index.Current;

    public CheckResult Check(int from, int to, string? text)
    {
        var t0 = System.Diagnostics.Stopwatch.StartNew();
        var net = Net;
        var result = new CheckResult { From = from, To = to, Input = text?.Trim() ?? "" };
        var (machine, _) = net.MatcherFor(from);
        result.States = machine.States.Count;
        result.PatternCount = machine.Patterns.Count;
        result.Normalized = TextNormalizer.Normalize(text);
        if (!TextNormalizer.IsReadable(result.Normalized))
        {
            result.Reason = "EMPTY_INPUT";
            return result;
        }
        result.MachineInput = $" {result.Normalized} ";             // word-boundary padding

        var (steps, emissions) = machine.Run(result.MachineInput);  // one scan of the text
        result.Steps = steps;
        result.Maximal = SignboardMatcher.Maximal(emissions);
        result.Dropped = emissions.Except(result.Maximal).ToList();

        var (reason, kase, judged) = Decide(net, result.Maximal, from, to);
        result.Reason = reason;
        result.Case = kase;
        result.Accepted = reason == "TAKES_YOU_THERE";
        result.SomeReach = reason == "MISSES_DESTINATION" && judged.Any(j => j.verdict == Verdict.Good);

        if (reason is not ("NO_MATCH" or "EMPTY_INPUT"))
        {
            result.Unrecognised = Unrecognised(result.MachineInput, result.Maximal);
            if (LooksMisspelt(result.Unrecognised, machine).Count > 0)
            {
                // part of the signboard looks like a misspelled word: do not decide on a guess
                result.Reason = "CHECK_SPELLING";
                result.Case = null;
                result.Accepted = false;
            }
        }
        if (result.Reason is "NO_MATCH" or "CHECK_SPELLING")
            result.Suggestions = Suggest(result.Normalized, machine);

        // one trip card per matched route, its most useful heading first
        foreach (var j in judged.OrderBy(j => j.verdict switch { Verdict.Good => 0, Verdict.Miss => 1, _ => 2 }).GroupBy(j => j.route.RouteId).Select(g => g.First()))
            result.Trips.Add(BuildTrip(net, j.route, j.heading, j.verdict, from, to));
        result.Trips = result.Trips.OrderBy(t => (int)t.Verdict).ThenBy(t => t.Route.RouteId).ToList();
        result.Ms = t0.Elapsed.TotalMilliseconds;
        return result;
    }

    // ------------------------------------------------------------------ decision (three answers)
    public static (string reason, int? kase, List<(RouteInfo route, string heading, Verdict verdict)> judged)
        Decide(Network net, List<Emission> maximal, int from, int to)
    {
        var judged = new List<(RouteInfo route, string heading, Verdict verdict)>();
        if (maximal.Count == 0) return ("NO_MATCH", null, judged);

        // Route tracing: ONE jeepney shows the whole signboard, so it must explain every recognised text.
        var groups = maximal.GroupBy(e => (e.Start, e.End))
            .Select(g => g.Select(e => (e.Pattern.RouteId, e.Pattern.Heading)).ToHashSet()).ToList();
        var common = groups.Skip(1).Aggregate(new HashSet<(int, string)>(groups[0]), (acc, s) => { acc.IntersectWith(s); return acc; });
        bool mixed = common.Count == 0;
        var pairs = (mixed ? groups.SelectMany(g => g).ToHashSet() : common).OrderBy(p => p.Item1).ThenBy(p => p.Item2);
        foreach (var (rid, heading) in pairs)
            judged.Add((net.Routes[rid], heading, Classify(net, net.Routes[rid], heading, from, to)));

        // The jeepneys on your side of the road that could be showing this signboard:
        var couldBe = judged.Where(j => j.verdict != Verdict.Wrong).GroupBy(j => j.route.RouteId)
            .Select(g => g.Any(j => j.verdict == Verdict.Good)).ToList();
        if (couldBe.Count == 0) return ("WRONG_DIRECTION", 2, judged);        // every one is going the other way
        if (couldBe.All(good => good)) return ("TAKES_YOU_THERE", 1, judged);  // whichever it is, it takes you there
        return ("MISSES_DESTINATION", 3, judged);                              // it may not (or does not) reach your destination
    }

    /// <summary>GOOD (gets you there), WRONG (heading away), or MISS (goes that way but never arrives).</summary>
    public static Verdict Classify(Network net, RouteInfo r, string heading, int from, int to)
    {
        var ahead = net.Ahead(r, from, heading);
        if (ahead.Contains(to)) return Verdict.Good;
        if (r.Path.Contains(to)) return Verdict.Wrong;              // the destination is on this route, but behind you
        if (ahead.Count == 0) return Verdict.Miss;                  // leaves the map toward an off-map terminal
        if (Angle(net, from, ahead[0], to) > 110) return Verdict.Wrong;   // moves away from the destination
        return Verdict.Miss;                                        // goes that way but ends or turns off first
    }

    private static double Angle(Network net, int here, int next, int dest)
    {
        var h = net.Stops[here]; var n = net.Stops[next]; var d = net.Stops[dest];
        double ax = n.X - h.X, ay = n.Y - h.Y, bx = d.X - h.X, by = d.Y - h.Y;
        double na = Math.Sqrt(ax * ax + ay * ay), nb = Math.Sqrt(bx * bx + by * by);
        if (na == 0 || nb == 0) return 0;
        return Math.Acos(Math.Clamp((ax * bx + ay * by) / (na * nb), -1, 1)) * 180 / Math.PI;
    }

    // ------------------------------------------------------------------ trip card + map path
    private Trip BuildTrip(Network net, RouteInfo r, string heading, Verdict verdict, int from, int to)
    {
        var ahead = net.Ahead(r, from, heading);
        var legs = new List<Leg>();
        var path = new List<int> { from };
        int prev = from;
        foreach (var id in ahead)
        {
            var seg = r.Segments.FirstOrDefault(g => (g.FromStopId == prev && g.ToStopId == id) || (g.FromStopId == id && g.ToStopId == prev));
            if (seg != null) legs.Add(new Leg { Type = "road", Name = seg.Road });
            var s = net.Stops[id];
            legs.Add(new Leg { Type = "stop", Name = s.Name, StopId = id, Landmarks = s.Landmarks });
            path.Add(id);
            prev = id;
            if (id == to && verdict == Verdict.Good) break;
        }
        var off = heading == "FWD" ? r.EndOff : r.StartOff;
        if (off != null && (legs.Count == 0 || legs[^1].StopId != to)) legs.Add(new Leg { Type = "off", Name = off });

        decimal? fare = null;
        if (verdict == Verdict.Good)
            fare = _fares.ForKm(_fares.RoadKm(path.Select(id => (net.Stops[id].Lat, net.Stops[id].Lng)).ToList()));
        return new Trip { Route = r, Heading = heading, Toward = net.Toward(r, heading), Verdict = verdict, Legs = legs,
                          Path = path, FareMin = _fares.Options.MinimumFare, Fare = fare };
    }

    // ------------------------------------------------------------------ helpers
    /// <summary>Words of the typed text that no recognised signboard text covers.</summary>
    private static List<string> Unrecognised(string text, List<Emission> maximal)
    {
        var covered = new bool[text.Length];
        foreach (var e in maximal)
            for (int i = e.Start; i <= e.End; i++) covered[i] = true;
        var words = new List<string>();
        foreach (var (word, start) in Words(text))
            if (Enumerable.Range(start, word.Length).Any(i => !covered[i]) && word is not ("-" or "/" or "via"))
                words.Add(word);
        return words;
    }

    private static IEnumerable<(string word, int start)> Words(string text)
    {
        int i = 0;
        while (i < text.Length)
        {
            while (i < text.Length && text[i] == ' ') i++;
            int s = i;
            while (i < text.Length && text[i] != ' ') i++;
            if (i > s) yield return (text[s..i], s);
        }
    }

    /// <summary>Unrecognised words that are 1-2 letters away from a word on this stop's signboards.</summary>
    private static List<string> LooksMisspelt(List<string> words, SignboardMatcher machine)
    {
        var vocab = machine.Patterns.SelectMany(p => p.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(w => w is not ("-" or "/" or "via")).ToHashSet();
        return words.Where(w => vocab.Any(v => StringSimilarity.Levenshtein(w, v) <= (v.Length <= 4 ? 1 : 2)
                                                && Math.Abs(w.Length - v.Length) <= 2)).ToList();
    }

    /// <summary>"Did you mean": the closest signboard texts at this stop (Levenshtein / Jaro-Winkler).</summary>
    private List<Suggestion> Suggest(string normalized, SignboardMatcher machine) =>
        machine.Patterns.GroupBy(p => p.Text.Trim())
            .Select(g => new Suggestion { Text = g.First().Alias, Routes = g.Select(p => p.RouteCode).Distinct().ToList(),
                                          Score = StringSimilarity.Score(normalized, g.Key) })
            .Where(s => s.Score >= _opt.SuggestThreshold)
            .OrderByDescending(s => s.Score).Take(_opt.MaxSuggestions).ToList();

    // ------------------------------------------------------------------ before typing: what to look for
    public List<GuideRoute> Guide(int from, int to)
    {
        var net = Net;
        if (from == to || !net.Stops.ContainsKey(from) || !net.Stops.ContainsKey(to)) return new();
        var (machine, rows) = net.MatcherFor(from);
        var byRoute = new Dictionary<int, GuideRoute>();
        foreach (var row in rows)
        {
            var r = net.Routes[row.RouteId];
            if (Classify(net, r, row.Heading, from, to) != Verdict.Good) continue;
            var (_, emissions) = machine.Run(row.Text);
            var (reason, _, _) = Decide(net, SignboardMatcher.Maximal(emissions), from, to);
            if (!byRoute.TryGetValue(r.RouteId, out var g)) byRoute[r.RouteId] = g = new GuideRoute { Route = r, Heading = row.Heading, Toward = row.Toward };
            if (g.Signboards.All(s => s.text != row.Alias)) g.Signboards.Add((row.Alias, reason == "TAKES_YOU_THERE"));
        }
        foreach (var g in byRoute.Values) g.Signboards.Sort((a, b) => b.unique.CompareTo(a.unique));
        return byRoute.Values.OrderBy(g => g.Route.RouteId).ToList();
    }

    /// <summary>The closest stop to the phone's position (never stored).</summary>
    public StopInfo? Nearest(double lat, double lng) =>
        Net.ActiveStops.Select(s => (s, km: Geo.Km(lat, lng, s.Lat, s.Lng))).Where(x => x.km <= 2.0)
            .OrderBy(x => x.km).Select(x => x.s).FirstOrDefault();
}
