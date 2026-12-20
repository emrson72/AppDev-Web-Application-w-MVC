using SignSakay.Data;
using SignSakay.Models.Requests;
using SignSakay.Models.ViewModels;
using SignSakay.Services.Matching;
using SignSakay.Services.Signboards;

namespace SignSakay.Services;

// The services the controllers depend on. Controllers only see these interfaces, so each part
// can be tested or replaced on its own (Dependency Injection is set up in Program.cs).

/// <summary>The jeepney route network kept in memory, reloaded from the database after admin changes.</summary>
public interface IRouteNetwork
{
    Network Current { get; }
    Task RefreshAsync(AppDbContext db);
}

/// <summary>Fare estimate for a ride (LTFRB traditional jeepney fare).</summary>
public interface IFareEstimator
{
    FareOptions Options { get; }
    decimal ForKm(double km);
    double RoadKm(IReadOnlyList<(double lat, double lng)> points);
}

/// <summary>Business rules: which jeepneys take you there, and is this signboard the right one.</summary>
public interface ITripChecker
{
    CheckResult Check(int from, int to, string? text);
    List<GuideRoute> Guide(int from, int to);
    StopInfo? Nearest(double lat, double lng);
}

/// <summary>Builds the view model of the Check page from the commuter's request.</summary>
public interface ICheckPageService
{
    CheckViewModel Build(CheckRequest request, bool inputIsValid);
}

/// <summary>Read-only route catalogue for commuters: list, one route's details, and the data sources.</summary>
public interface IRouteCatalog
{
    RoutesIndexViewModel Index();
    RouteDetailsViewModel? Details(string code);
}
