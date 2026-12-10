using System.ComponentModel.DataAnnotations;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Enums;

namespace AirportManagement.Web.Models;

public class HomeViewModel
{
    public IReadOnlyList<FlightDto> Departures { get; set; } = [];
    public IReadOnlyList<FlightDto> Arrivals { get; set; } = [];
    public IReadOnlyList<DestinationCard> Destinations { get; set; } = [];
    public string DefaultDate { get; set; } = DateTime.Today.AddDays(7).ToString("yyyy-MM-dd");
}

public record DestinationCard(string Key, string Iata, string City, string CountryCode, string Tag, decimal? FromPrice, int? Minutes);

public class FlightSearchViewModel
{
    public string From { get; set; } = "IST";
    public string To { get; set; } = "";
    public string? FromLabel { get; set; }
    public string? ToLabel { get; set; }
    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(7));
    public SeatClass Cabin { get; set; } = SeatClass.Economy;
    public IReadOnlyList<ItineraryDto> Results { get; set; } = [];
    public string? Error { get; set; }

    /// <summary>Sınıf çarpanı (SeatLayout ile aynı: Ekonomi 1, Business 2,5, First 4).</summary>
    public decimal Multiplier => Cabin switch { SeatClass.First => 4m, SeatClass.Business => 2.5m, _ => 1m };
}

public class SeatSelectionViewModel
{
    public SeatClass Cabin { get; set; }
    public IReadOnlyList<SeatLeg> Legs { get; set; } = [];
    public decimal Total => Legs.Sum(l => l.Price);
}

public record SeatLeg(FlightDto Flight, SeatMapDto Map, decimal Price);

public class PaymentViewModel
{
    public IReadOnlyList<ReservationDto> Reservations { get; set; } = [];
    public decimal Outstanding => Reservations.Sum(r => r.OutstandingAmount);
    public string Pnrs => string.Join(",", Reservations.Select(r => r.PnrCode));
}

public class LookupViewModel
{
    [Required(ErrorMessage = "PNR zorunludur."), StringLength(6, MinimumLength = 6, ErrorMessage = "PNR 6 karakterdir.")]
    public string Pnr { get; set; } = "";
    [Required(ErrorMessage = "Soyad zorunludur.")]
    public string LastName { get; set; } = "";
    public IReadOnlyList<TicketDto> Tickets { get; set; } = [];
    public BoardingPassDto? BoardingPass { get; set; }
}

public class LoginViewModel
{
    [Required(ErrorMessage = "E-posta zorunludur."), EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    public string Email { get; set; } = "";
    [Required(ErrorMessage = "Parola zorunludur.")]
    public string Password { get; set; } = "";
    public string? ReturnUrl { get; set; }
}

public class AccountViewModel
{
    public UserDto? User { get; set; }
    public PassengerDto? Profile { get; set; }
    public IReadOnlyList<ReservationSummaryDto> Reservations { get; set; } = [];
    public IReadOnlyList<TicketDto> Tickets { get; set; } = [];
}

/// <summary>Yönetim paneli tablo sayfası: DevExtreme DataGrid'e JSON olarak verilir.</summary>
public class GridPageViewModel
{
    public string Title { get; set; } = "";
    public string Icon { get; set; } = "bi-table";
    public string Description { get; set; } = "";
    public object Data { get; set; } = Array.Empty<object>();
    public IReadOnlyList<GridColumn> Columns { get; set; } = [];
    public string? Error { get; set; }
    public string KeyField { get; set; } = "id";
    public bool FlightActions { get; set; }
    /// <summary>reviews | feedback | activity — satır işlemleri için</summary>
    public string? Kind { get; set; }
}

public record GridColumn(string Field, string Caption, string? Type = null, string? Format = null, int? Width = null);
