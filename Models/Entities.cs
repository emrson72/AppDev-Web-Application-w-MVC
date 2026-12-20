using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SignSakay.Models;

/// <summary>A place commuters name (a jeepney stop), e.g. Quiapo.</summary>
public class Stop
{
    public int StopId { get; set; }

    [Required, StringLength(40)]
    public string Code { get; set; } = "";                 // e.g. "stop-shop" (same id as in SignSakay's corridor.json)

    [Required, StringLength(100), Display(Name = "Stop name")]
    public string Name { get; set; } = "";

    [Required, StringLength(60), Display(Name = "Group")]
    public string GroupName { get; set; } = "";            // Rizal Avenue – Taft (LRT-1) / Sta. Mesa / ...

    [StringLength(100)]
    public string? Area { get; set; }

    [Display(Name = "Map X")] public int MapX { get; set; }   // position on the schematic map
    [Display(Name = "Map Y")] public int MapY { get; set; }

    [Column(TypeName = "decimal(9,6)")] public decimal Latitude { get; set; }     // GPS "use my location" and fares
    [Column(TypeName = "decimal(9,6)")] public decimal Longitude { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    public List<Landmark> Landmarks { get; set; } = new();
}

[Table("Routes")]
public class JeepneyRoute
{
    [Key]
    public int RouteId { get; set; }

    [Required, StringLength(10)]
    public string Code { get; set; } = "";                  // R1 ... R17

    [Required, StringLength(120), Display(Name = "Route name")]
    public string Name { get; set; } = "";

    [StringLength(40), Display(Name = "LTFRB code")]
    public string? LtfrbCode { get; set; }

    [StringLength(400)]
    public string? Description { get; set; }

    [StringLength(9)]
    public string Color { get; set; } = "#ff2dc2";

    [StringLength(1000), Display(Name = "Sources checked")]
    public string? Source { get; set; }

    [StringLength(60), Display(Name = "Terminal before the first stop (off the map)")]
    public string? StartOff { get; set; }

    [StringLength(60), Display(Name = "Terminal after the last stop (off the map)")]
    public string? EndOff { get; set; }

    [Column(TypeName = "decimal(8,2)"), Display(Name = "Estimated fare, whole route (₱)")]
    public decimal? EstimatedFare { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    public List<RouteStop> RouteStops { get; set; } = new();
    public List<RouteSegment> Segments { get; set; } = new();
    public List<SignboardAlias> Aliases { get; set; } = new();
}

/// <summary>The path of a route, in order. FWD = toward the LAST stop, BWD = toward the first.</summary>
public class RouteStop
{
    public int RouteStopId { get; set; }
    public int RouteId { get; set; }
    public JeepneyRoute? Route { get; set; }
    public int StopId { get; set; }
    public Stop? Stop { get; set; }
    public int SequenceNo { get; set; }
}

/// <summary>A stretch where the route uses another road and skips the stops in between.</summary>
public class RouteSegment
{
    public int RouteSegmentId { get; set; }
    public int RouteId { get; set; }
    public int FromStopId { get; set; }
    public int ToStopId { get; set; }
    [Required, StringLength(120)] public string Road { get; set; } = "";
}

/// <summary>A text shown on the signboard of a route (SignSakay calls these "aliases").</summary>
public class SignboardAlias
{
    [Key]
    public int AliasId { get; set; }

    public int RouteId { get; set; }
    public JeepneyRoute? Route { get; set; }

    [Required, StringLength(60), Display(Name = "Signboard text")]
    public string AliasText { get; set; } = "";

    [Required, StringLength(60)]
    public string NormalizedText { get; set; } = "";

    [Required, StringLength(12)]
    public string Kind { get; set; } = "TERMINAL";          // TERMINAL / ROAD / LANDMARK / ABBREVIATION / LOCAL

    /// <summary>FWD / BWD = shown only when the jeepney heads that way along its path; BOTH = always.</summary>
    [Required, StringLength(4), Display(Name = "Shown when heading")]
    public string Direction { get; set; } = "BOTH";
}

public class Landmark
{
    public int LandmarkId { get; set; }
    public int StopId { get; set; }
    public Stop? Stop { get; set; }

    [Required, StringLength(100), Display(Name = "Landmark")]
    public string Name { get; set; } = "";

    [StringLength(20)] public string Type { get; set; } = "landmark";

    [Display(Name = "Walk (minutes)")] public int WalkMinutes { get; set; } = 2;
}

public static class Kinds
{
    public static readonly string[] All = { "TERMINAL", "ROAD", "LANDMARK", "ABBREVIATION", "LOCAL" };
    public static readonly string[] Directions = { "BOTH", "FWD", "BWD" };
}
