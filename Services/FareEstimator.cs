using Microsoft.Extensions.Options;
using SignSakay.Services.Matching;

namespace SignSakay.Services;

/// <summary>
/// Estimated traditional-jeepney fare: minimum fare for the first kilometres, then a rate per
/// kilometre (values in appsettings.json). Always shown as an estimate, never as the official fare.
/// </summary>
public class FareEstimator : IFareEstimator
{
    private readonly FareOptions _opt;
    public FareEstimator(IOptions<FareOptions> opt) => _opt = opt.Value;

    public FareOptions Options => _opt;

    public decimal ForKm(double km)
    {
        double extra = Math.Max(0, km - _opt.FirstKilometers);
        return _opt.MinimumFare + (decimal)Math.Ceiling(extra) * _opt.PerKilometer;
    }

    /// <summary>Road distance along a list of points (straight lines x road factor).</summary>
    public double RoadKm(IReadOnlyList<(double lat, double lng)> points)
    {
        double km = 0;
        for (int i = 1; i < points.Count; i++)
            km += Geo.Km(points[i - 1].lat, points[i - 1].lng, points[i].lat, points[i].lng);
        return km * _opt.RoadFactor;
    }
}
