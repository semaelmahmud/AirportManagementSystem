namespace AirportManagement.Application.Common;

/// <summary>Coğrafi hesaplar: iki koordinat arası büyük daire (haversine) mesafesi ve tahmini blok süresi.</summary>
public static class GeoMath
{
    private const double EarthRadiusKm = 6371.0;

    public static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        static double Rad(double d) => d * Math.PI / 180.0;
        var dLat = Rad(lat2 - lat1);
        var dLon = Rad(lon2 - lon1);
        var h = Math.Pow(Math.Sin(dLat / 2), 2) + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Pow(Math.Sin(dLon / 2), 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Sqrt(h));
    }

    /// <summary>Tahmini blok süresi (dk): ortalama 820 km/sa seyir + 32 dk kalkış/iniş/taksi payı.</summary>
    public static int EstimatedBlockMinutes(double distanceKm) => (int)Math.Round(distanceKm / 820.0 * 60 + 32);
}
