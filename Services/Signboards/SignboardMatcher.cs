namespace SignSakay.Services.Signboards;

/// <summary>One signboard text in a stop's dictionary, labelled (route, heading).</summary>
public class Pattern
{
    public int Pid { get; init; }
    public int RouteId { get; init; }
    public string RouteCode { get; init; } = "";
    public string Heading { get; init; } = "";      // FWD / BWD
    public string Toward { get; init; } = "";       // where a jeepney going this way ends, e.g. "Punta"
    public string Alias { get; init; } = "";        // as stored, e.g. "STOP N SHOP"
    public string Text { get; init; } = "";         // after nu + padding, e.g. " stop n shop "
}

public class State
{
    public int Id { get; init; }
    public string Label { get; init; } = "";        // the prefix this state stands for
    public Dictionary<char, int> Children { get; } = new();   // goto (trie) edges
    public int Fail { get; set; }                   // failure link
    public List<int> Own { get; } = new();          // patterns that END exactly here
    public List<int> Output { get; set; } = new();  // texts found at this node (own + inherited via the fallback link)
}

/// <summary>A step of the scan: read one character, move to a node, report the texts found there.</summary>
public record Step(int Index, char Symbol, int From, int To, IReadOnlyList<int> Output);

/// <summary>An occurrence of a signboard text in the input: from position Start to End.</summary>
public record Emission(Pattern Pattern, int Start, int End)
{
    public int Length => End - Start;
}

/// <summary>
/// Finds every known signboard text inside what the commuter typed, in one left-to-right scan.
/// Uses the Aho-Corasick string-matching algorithm: a prefix tree (trie) of all signboard texts at a stop,
/// plus fallback links so the scan never goes back. One matcher is built per stop and cached.
/// </summary>
public class SignboardMatcher
{
    public List<State> States { get; } = new();
    public List<Pattern> Patterns { get; } = new();

    public static SignboardMatcher Compile(IEnumerable<Pattern> patterns)
    {
        var a = new SignboardMatcher();
        a.States.Add(new State { Id = 0, Label = "" });               // root = empty prefix

        // Step 1: trie of the success (goto) transitions
        foreach (var p in patterns)
        {
            if (string.IsNullOrWhiteSpace(p.Text)) continue;
            if (a.Patterns.Any(x => x.RouteId == p.RouteId && x.Heading == p.Heading && x.Text == p.Text)) continue;
            var pat = new Pattern { Pid = a.Patterns.Count, RouteId = p.RouteId, RouteCode = p.RouteCode, Heading = p.Heading,
                                    Toward = p.Toward, Alias = p.Alias, Text = p.Text };
            a.Patterns.Add(pat);
            int q = 0;
            foreach (var ch in pat.Text)
            {
                if (!a.States[q].Children.TryGetValue(ch, out var next))
                {
                    next = a.States.Count;
                    a.States.Add(new State { Id = next, Label = a.States[q].Label + ch });
                    a.States[q].Children[ch] = next;
                }
                q = next;
            }
            a.States[q].Own.Add(pat.Pid);
        }

        // Steps 2 + 3: breadth-first fallback links, then each node inherits the texts of its fallback node
        var queue = new Queue<int>();
        a.States[0].Output = new List<int>(a.States[0].Own);
        foreach (var v in a.States[0].Children.Values)
        {
            a.States[v].Fail = 0;
            a.States[v].Output = new List<int>(a.States[v].Own);
            queue.Enqueue(v);
        }
        while (queue.Count > 0)
        {
            int u = queue.Dequeue();
            foreach (var (ch, v) in a.States[u].Children)
            {
                queue.Enqueue(v);
                a.States[v].Fail = a.Delta(a.States[u].Fail, ch);
                a.States[v].Output = a.States[v].Own.Union(a.States[a.States[v].Fail].Output).OrderBy(x => x).ToList();
            }
        }
        return a;
    }

    /// <summary>Next node for a character: follow the child, or fallback links until one exists (the root loops).</summary>
    public int Delta(int q, char ch)
    {
        while (true)
        {
            if (States[q].Children.TryGetValue(ch, out var next)) return next;
            if (q == 0) return 0;
            q = States[q].Fail;
        }
    }

    /// <summary>Scan the text once, left to right (O(n)), reporting every signboard text found.</summary>
    public (List<Step> steps, List<Emission> emissions) Run(string input)
    {
        var steps = new List<Step>();
        var emissions = new List<Emission>();
        int q = 0;
        for (int i = 0; i < input.Length; i++)
        {
            int next = Delta(q, input[i]);
            var output = States[next].Output;
            steps.Add(new Step(i, input[i], q, next, output));
            foreach (var pid in output)
            {
                var p = Patterns[pid];
                emissions.Add(new Emission(p, i - p.Text.Length + 1, i));
            }
            q = next;
        }
        return (steps, emissions);
    }

    /// <summary>Maximal-match rule: drop every occurrence lying completely inside a longer one.</summary>
    public static List<Emission> Maximal(List<Emission> emissions) =>
        emissions.Where(e => !emissions.Any(o => o.Start <= e.Start && e.End <= o.End && o.Length > e.Length)).ToList();
}
