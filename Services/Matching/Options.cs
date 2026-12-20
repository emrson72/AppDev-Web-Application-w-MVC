namespace SignSakay.Services.Matching;

/// <summary>Matching thresholds, set in appsettings.json so they can be tuned without code changes.</summary>
public class MatchingOptions
{
    public double FuzzyThreshold { get; set; } = 0.82;    // lowest fuzzy score that still counts as a match
    public double AmbiguityMargin { get; set; } = 0.06;   // routes this close to the best score are "almost equal"
    public int PrefixMinLength { get; set; } = 3;         // shortest text that may be completed by the Trie
    public double PrefixConfidence { get; set; } = 0.92;
    public int MaxSuggestions { get; set; } = 3;
    public double SuggestThreshold { get; set; } = 0.55;  // "Did you mean" only shows texts at least this close
    public int MaxChips { get; set; } = 8;
    public int MaxAutocomplete { get; set; } = 6;
}

public class FareOptions
{
    public decimal MinimumFare { get; set; } = 14m;
    public double FirstKilometers { get; set; } = 4;
    public decimal PerKilometer { get; set; } = 2m;
    public double RoadFactor { get; set; } = 1.1;        // road distance is longer than a straight line
    public string Note { get; set; } = "";
}
