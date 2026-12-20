using System.ComponentModel.DataAnnotations;
using SignSakay.Services.Signboards;

namespace SignSakay.Models.ViewModels;

public class CheckViewModel
{
    public List<IGrouping<string, StopInfo>> StopGroups { get; init; } = new();
    public int? From { get; init; }
    public int? To { get; init; }
    public string? Text { get; init; }
    public StopInfo? FromStop { get; init; }
    public StopInfo? ToStop { get; init; }
    public List<GuideRoute> Guide { get; init; } = new();
    public CheckResult? Result { get; init; }
    public required SignSakay.Services.MapModel Map { get; init; }
    public List<Example> Examples { get; init; } = new();
    public bool Ready => From != null && To != null && From != To;
}

public record Example(string Case, string Text, int From, int To, string FromName, string ToName, string Note);

public class HomeViewModel
{
    public required SignSakay.Services.MapModel Map { get; init; }
    public int PlaceCount { get; init; }
    public int RouteCount { get; init; }
}

/// <summary>One line in the route list.</summary>
public record RouteSummary(string Code, string Name, string? LtfrbCode, string Color, decimal? EstimatedFare,
    string FirstStop, string LastStop, int StopCount);

public record SourceLink(string Title, string Url);

public class RoutesIndexViewModel
{
    public List<RouteSummary> Routes { get; init; } = new();
    public required SignSakay.Services.MapModel Map { get; init; }
    public List<SourceLink> Sources { get; init; } = new();
    public List<string> Changes { get; init; } = new();
}

public class RouteDetailsViewModel
{
    public required RouteSummary Route { get; init; }
    public List<StopInfo> Stops { get; init; } = new();
    public List<string> SideRoads { get; init; } = new();
    public List<string> Signboards { get; init; } = new();
    public List<string> OtherTexts { get; init; } = new();
    public List<string> CheckedAgainst { get; init; } = new();
    public required SignSakay.Services.MapModel Map { get; init; }
}

public class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public class RouteEditViewModel
{
    public int RouteId { get; set; }

    [Required, StringLength(10), Display(Name = "Route code")]
    public string Code { get; set; } = "";

    [Required, StringLength(120), Display(Name = "Route name")]
    public string Name { get; set; } = "";

    [StringLength(40), Display(Name = "LTFRB code")]
    public string? LtfrbCode { get; set; }

    [StringLength(400)]
    public string? Description { get; set; }

    [Display(Name = "Map colour")]
    public string Color { get; set; } = "#ff2dc2";

    [Range(0, 999), Display(Name = "Estimated fare, whole route (₱)")]
    public decimal? EstimatedFare { get; set; }

    [Display(Name = "Recalculate the fare from the stops")]
    public bool RecalculateFare { get; set; } = true;

    [StringLength(60), Display(Name = "Terminal before the first stop (off the map)")]
    public string? StartOff { get; set; }

    [StringLength(60), Display(Name = "Terminal after the last stop (off the map)")]
    public string? EndOff { get; set; }

    /// <summary>Stop ids from first to last. FWD = toward the last stop.</summary>
    public List<int> Path { get; set; } = new();
}

public class AccountCreateViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required, MinLength(8), DataType(DataType.Password)]
    public string Password { get; set; } = "";
}

public class ChangePasswordViewModel
{
    [Required, DataType(DataType.Password), Display(Name = "Current password")]
    public string Current { get; set; } = "";

    [Required, MinLength(8), DataType(DataType.Password), Display(Name = "New password")]
    public string New { get; set; } = "";
}
