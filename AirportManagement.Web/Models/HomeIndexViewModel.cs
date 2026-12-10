namespace AirportManagement.Web.Models;

/// <summary>
/// Ana sayfanın ihtiyaç duyduğu tüm veriler.
/// MVC kuralı: View hesaplama yapmaz, sadece bu modeldeki hazır verileri gösterir.
/// </summary>
public class HomeIndexViewModel
{
    public string NextDeparture { get; init; } = string.Empty;
    public IReadOnlyList<UpcomingFlightViewModel> UpcomingFlights { get; init; } = [];
    public IReadOnlyList<ServiceItemViewModel> Services { get; init; } = [];
    public IReadOnlyList<StatItemViewModel> Stats { get; init; } = [];
}

public class UpcomingFlightViewModel
{
    public string FlightNumber { get; init; } = string.Empty;
    public string Airline { get; init; } = string.Empty;
    public string DestinationCity { get; init; } = string.Empty;
    public string DestinationCode { get; init; } = string.Empty;
    public DateTime DepartureTime { get; init; }
    public string Terminal { get; init; } = string.Empty;
    public string Gate { get; init; } = string.Empty;

    /// <summary>Uçuş durumu: Scheduled, Boarding, Delayed, Departed, Cancelled ...</summary>
    public string Status { get; init; } = "Scheduled";

    /// <summary>Durumun Türkçe karşılığı (ekranda görünen metin).</summary>
    public string StatusText => Status switch
    {
        "Planned" => "Planlandı",
        "Scheduled" => "Zamanında",
        "Boarding" => "Biniş başladı",
        "Departed" => "Kalktı",
        "Arrived" => "İndi",
        "Delayed" => "Gecikmeli",
        "Cancelled" => "İptal",
        _ => Status
    };

    /// <summary>Durum rozetinin rengi için CSS sınıfı (design-system.css).</summary>
    public string StatusCssClass => Status switch
    {
        "Boarding" => "am-status-boarding",
        "Delayed" => "am-status-delayed",
        "Departed" or "Arrived" => "am-status-departed",
        "Cancelled" => "am-status-cancelled",
        _ => "am-status-scheduled"
    };
}

public record ServiceItemViewModel(string Icon, string Title, string Description, string PageKey);

public record StatItemViewModel(string Value, string Label);
