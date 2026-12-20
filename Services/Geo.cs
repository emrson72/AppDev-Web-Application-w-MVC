namespace SignSakay.Services;

public static class Geo
{
    /// <summary>Straight-line distance in kilometres (haversine formula).</summary>
    public static double Km(double lat1, double lng1, double lat2, double lng2)
    {
        const double R = 6371.0;
        double dLat = ToRad(lat2 - lat1), dLng = ToRad(lng2 - lng1);
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Cos(ToRad(lat1)) * Math.Cos(ToRad(lat2)) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        return 2 * R * Math.Asin(Math.Sqrt(a));
    }

    /// <summary>Northbound / Southbound / Eastbound / Westbound for travel from point 1 to point 2.</summary>
    public static string Compass(double lat1, double lng1, double lat2, double lng2)
    {
        double north = lat2 - lat1;
        double east = (lng2 - lng1) * Math.Cos(ToRad(lat1));
        if (Math.Abs(north) >= Math.Abs(east)) return north >= 0 ? "Northbound" : "Southbound";
        return east >= 0 ? "Eastbound" : "Westbound";
    }

    public static string Opposite(string direction) => direction switch
    {
        "Northbound" => "Southbound", "Southbound" => "Northbound",
        "Eastbound" => "Westbound", "Westbound" => "Eastbound", _ => direction,
    };

    private static double ToRad(double deg) => deg * Math.PI / 180.0;
}
