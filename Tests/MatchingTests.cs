using Microsoft.Extensions.Options;
using SignSakay.Services;
using SignSakay.Services.Signboards;
using SignSakay.Services.Matching;
using Xunit;

namespace SignSakay.Tests;

/// <summary>Tests of the Model layer (no database, no browser).</summary>
public class NormalizerTests
{
    [Theory]
    [InlineData("MCU-Pasay Rotonda", "mcu - pasay rotonda")]
    [InlineData("STA.MESA", "sta mesa")]
    [InlineData("P.U.P.", "pup")]
    [InlineData("Stop & Shop", "stop and shop")]
    [InlineData("  cubao!! ", "cubao")]
    public void Normalizes(string raw, string expected) => Assert.Equal(expected, TextNormalizer.Normalize(raw));

    [Fact]
    public void LevenshteinCountsEdits() => Assert.Equal(1, StringSimilarity.Levenshtein("mco", "mcu"));
}

public class SignboardMatcherTests
{
    private static Pattern P(string route, string text) => new() { RouteCode = route, RouteId = route[1] - '0', Heading = "FWD", Alias = text, Text = text };

    [Fact]
    public void FindsEveryPatternInOnePass()   // the textbook example: he, she, his, hers in "ushers"
    {
        var a = SignboardMatcher.Compile(new[] { P("R1", "he"), P("R2", "she"), P("R3", "his"), P("R4", "hers") });
        var (steps, emissions) = a.Run("ushers");
        Assert.Equal(6, steps.Count);                                   // one transition per symbol
        Assert.Equal(new[] { "he", "hers", "she" }, emissions.Select(e => e.Pattern.Text).OrderBy(x => x));
    }

    [Fact]
    public void FailureLinkKeepsReading()   // paper Table 3 correction: after "mc", 'm' goes to q1, not the trap
    {
        var a = SignboardMatcher.Compile(new[] { P("R1", "mcu") });
        int q = a.Delta(a.Delta(0, 'm'), 'c');
        Assert.Equal("m", a.States[a.Delta(q, 'm')].Label);
    }

    [Fact]
    public void MaximalMatchDropsShorterInsideLonger()
    {
        var a = SignboardMatcher.Compile(new[] { P("R1", " baclaran "), P("R2", " baclaran via taft ") });
        var (_, e) = a.Run(" baclaran via taft ");
        Assert.Equal("R2", Assert.Single(SignboardMatcher.Maximal(e)).Pattern.RouteCode);
    }
}

public class AnswerTests
{
    // A line A - B - C - D (top to bottom). R1 runs A..D, R2 runs A..C. R1 says "DELTA" going FWD, both say "ALPHA" going BWD.
    private static TripChecker Build()
    {
        StopInfo S(int id, string name, int y) => new(id, name.ToLower(), name, "Line", 100, y, 14.6 - y / 1000.0, 121.0, true, new());
        var stops = new[] { S(1, "Alpha", 100), S(2, "Bravo", 200), S(3, "Charlie", 300), S(4, "Delta", 400) };
        AliasInfo A(int id, int route, string text, string dir) => new(id, route, text, TextNormalizer.Normalize(text), "TERMINAL", dir);
        var routes = new[]
        {
            new RouteInfo(1, "R1", "Alpha - Delta", null, "#f00", null, new() { 1, 2, 3, 4 }, null, null, 20, true, new(),
                new() { A(1, 1, "DELTA", "FWD"), A(2, 1, "ALPHA", "BWD"), A(3, 1, "ALPHA - DELTA", "BOTH"), A(7, 1, "LINE", "FWD") }),
            new RouteInfo(2, "R2", "Alpha - Charlie", null, "#00f", null, new() { 1, 2, 3 }, null, null, 20, true, new(),
                new() { A(4, 2, "CHARLIE", "FWD"), A(5, 2, "ALPHA", "BWD"), A(6, 2, "LINE", "FWD") }),
        };
        var index = new NetworkIndex();
        index.Set(new Network(stops, routes));
        return new TripChecker(index, new FareEstimator(Options.Create(new FareOptions())), Options.Create(new MatchingOptions()));
    }

    [Fact] public void Green_OneJeepney() => Assert.Equal("TAKES_YOU_THERE", Build().Check(2, 4, "delta").Reason);

    [Fact]   // both R1 and R2 say ALPHA going back, and both reach Alpha: whichever it is, board it
    public void Green_SeveralJeepneysAllGoThere()
    {
        var r = Build().Check(3, 1, "ALPHA");
        Assert.True(r.Accepted);
        Assert.Equal(2, r.Trips.Count);
    }

    [Fact] public void Red_WrongSideOfTheRoad() => Assert.Equal("WRONG_DIRECTION", Build().Check(3, 1, "DELTA").Reason);
    [Fact] public void Red_DoesNotReach() => Assert.Equal("MISSES_DESTINATION", Build().Check(1, 4, "CHARLIE").Reason);

    [Fact]   // LINE is on R1 (reaches Delta) and R2 (ends at Charlie): RED, but say which one goes there
    public void Red_OnlySomeGoThere()
    {
        var r = Build().Check(2, 4, "LINE");
        Assert.False(r.Accepted);
        Assert.Equal("MISSES_DESTINATION", r.Reason);
        Assert.True(r.SomeReach);
    }

    [Fact]
    public void TypoGetsSuggestions()
    {
        var r = Build().Check(2, 4, "DELTO");
        Assert.False(r.Accepted);
        Assert.Contains(r.Suggestions, s => s.Text == "DELTA");
    }

    [Fact]
    public void GuideListsOnlyRoutesThatGetYouThere()
    {
        var g = Build().Guide(1, 4);
        Assert.Equal("R1", Assert.Single(g).Route.Code);
    }

    [Fact]
    public void EmptyTextIsNotChecked() => Assert.Equal("EMPTY_INPUT", Build().Check(1, 4, "  !! ").Reason);

    [Fact]
    public void LandmarkTextStopsOncePassed()
    {
        // "CHARLIE MALL" names a landmark at Charlie: shown on the way there, not after.
        var stops = new[]
        {
            new StopInfo(1, "a", "Alpha", "Line", 100, 100, 14.6, 121.0, true, new()),
            new StopInfo(2, "b", "Bravo", "Line", 100, 200, 14.5, 121.0, true, new()),
            new StopInfo(3, "c", "Charlie", "Line", 100, 300, 14.4, 121.0, true, new() { new LandmarkInfo("Charlie Mall", "mall", 2) }),
            new StopInfo(4, "d", "Delta", "Line", 100, 400, 14.3, 121.0, true, new()),
        };
        var route = new RouteInfo(1, "R1", "Alpha - Delta", null, "#f00", null, new() { 1, 2, 3, 4 }, null, null, 20, true, new(),
            new() { new AliasInfo(1, 1, "DELTA", "delta", "TERMINAL", "FWD"), new AliasInfo(2, 1, "CHARLIE MALL", "charlie mall", "LANDMARK", "FWD") });
        var net = new Network(stops, new[] { route });
        Assert.Contains(net.DictionaryFor(2), p => p.Alias == "CHARLIE MALL");
        Assert.Contains(net.DictionaryFor(3), p => p.Alias == "CHARLIE MALL");      // still shown at the mall itself
        Assert.DoesNotContain(net.DictionaryFor(3), p => p.Alias == "CHARLIE MALL" && p.Heading == "BWD");
    }
}
