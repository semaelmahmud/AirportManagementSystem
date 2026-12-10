namespace AirportManagement.Core.DTOs;

/// <summary>Havadaki gerçek bir uçak (OpenSky Network ADS-B verisi).</summary>
public record LiveAircraftDto
{
    public string Icao24 { get; init; } = string.Empty;
    public string? Callsign { get; init; }
    public string? Airline { get; init; }
    public string OriginCountry { get; init; } = string.Empty;
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public double? AltitudeM { get; init; }
    public double? SpeedKmh { get; init; }
    public double? Heading { get; init; }
    public double? VerticalRate { get; init; }
    public bool OnGround { get; init; }
    public double DistanceKm { get; init; }
    public DateTime? LastContactUtc { get; init; }
}

/// <summary>Gerçekleşmiş gerçek bir uçuş (OpenSky Network uçuş kaydı).</summary>
public record LiveFlightDto
{
    public string Icao24 { get; init; } = string.Empty;
    public string? Callsign { get; init; }
    public string? Airline { get; init; }
    public string? FromIcao { get; init; }
    public string? FromIata { get; init; }
    public string? FromCity { get; init; }
    public string? ToIcao { get; init; }
    public string? ToIata { get; init; }
    public string? ToCity { get; init; }
    public DateTime FirstSeenUtc { get; init; }
    public DateTime LastSeenUtc { get; init; }
}

public record LiveAirspaceDto
{
    public string AirportIata { get; init; } = string.Empty;
    public string? AirportIcao { get; init; }
    public double RadiusKm { get; init; }
    public DateTime FetchedAtUtc { get; init; }
    public int Count => Aircraft.Count;
    public IReadOnlyList<LiveAircraftDto> Aircraft { get; init; } = [];
    public string Source { get; init; } = "OpenSky Network";
    public bool Available { get; init; } = true;
    public string? Message { get; init; }
}

public record LiveBoardDto
{
    public string AirportIata { get; init; } = string.Empty;
    public string? AirportIcao { get; init; }
    public DateTime FromUtc { get; init; }
    public DateTime ToUtc { get; init; }
    public IReadOnlyList<LiveFlightDto> Departures { get; init; } = [];
    public IReadOnlyList<LiveFlightDto> Arrivals { get; init; } = [];
    public string Source { get; init; } = "OpenSky Network";
    public bool Available { get; init; } = true;
    public string? Message { get; init; }
}
