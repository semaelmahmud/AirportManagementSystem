using AirportManagement.Core.Enums;

namespace AirportManagement.Core.DTOs;

/// <summary>Yönetici paneli (Dashboard) için tüm özet veriler — tek istekte gelir.</summary>
public record DashboardDto
{
    public int TotalPassengers { get; init; }
    public int TodayFlights { get; init; }
    public int ActiveFlights { get; init; }
    public int DelayedFlights { get; init; }
    public int CancelledFlightsToday { get; init; }
    public int TotalEmployees { get; init; }
    public int BaggageInProcess { get; init; }
    public int LostBaggage { get; init; }
    public decimal TodayRevenue { get; init; }
    public decimal MonthRevenue { get; init; }
    public int UnreadNotifications { get; init; }

    public IReadOnlyList<ChartPointDto> PassengersLast7Days { get; init; } = [];
    public IReadOnlyList<ChartPointDto> FlightStatusBreakdown { get; init; } = [];
    public IReadOnlyList<ChartPointDto> MonthlyRevenue { get; init; } = [];
    public IReadOnlyList<ChartPointDto> BaggageStatusBreakdown { get; init; } = [];
    public IReadOnlyList<FlightDto> UpcomingFlights { get; init; } = [];
    public IReadOnlyList<NotificationDto> RecentNotifications { get; init; } = [];
}

public record FlightReportRowDto
{
    public string FlightNumber { get; init; } = string.Empty;
    public string Route { get; init; } = string.Empty;
    public DateTime ScheduledDeparture { get; init; }
    public FlightStatus Status { get; init; }
    public int Capacity { get; init; }
    public int PassengerCount { get; init; }
    public double LoadFactor => Capacity == 0 ? 0 : Math.Round(PassengerCount * 100.0 / Capacity, 1);
    public int DelayMinutes { get; init; }
    public string? GateNumber { get; init; }
}

public record DailyFlightReportDto
{
    public DateOnly Date { get; init; }
    public int TotalFlights { get; init; }
    public int Departed { get; init; }
    public int Delayed { get; init; }
    public int Cancelled { get; init; }
    public int TotalPassengers { get; init; }
    public IReadOnlyList<FlightReportRowDto> Rows { get; init; } = [];
}

public record MonthlyFlightReportDto
{
    public int Year { get; init; }
    public int Month { get; init; }
    public int TotalFlights { get; init; }
    public int Delayed { get; init; }
    public int Cancelled { get; init; }
    public int TotalPassengers { get; init; }
    public double AverageLoadFactor { get; init; }
    public IReadOnlyList<ChartPointDto> FlightsPerDay { get; init; } = [];
    public IReadOnlyList<ChartPointDto> TopRoutes { get; init; } = [];
}

public record PassengerReportRowDto
{
    public int PassengerId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Nationality { get; init; } = string.Empty;
    public int ReservationCount { get; init; }
    public int TicketCount { get; init; }
    public decimal TotalSpent { get; init; }
}

public record RevenueReportDto
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public decimal Gross { get; init; }
    public decimal Refunds { get; init; }
    public decimal Net => Gross - Refunds;
    public int PaymentCount { get; init; }
    public IReadOnlyList<ChartPointDto> ByDay { get; init; } = [];
    public IReadOnlyList<ChartPointDto> ByMethod { get; init; } = [];
}

public record BaggageReportDto
{
    public int Total { get; init; }
    public decimal AverageWeightKg { get; init; }
    public decimal TotalWeightKg { get; init; }
    public IReadOnlyList<ChartPointDto> ByStatus { get; init; } = [];
    public IReadOnlyList<BaggageDto> LostOrDamaged { get; init; } = [];
}

public record EmployeeReportRowDto
{
    public string EmployeeNumber { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string DepartmentName { get; init; } = string.Empty;
    public string Position { get; init; } = string.Empty;
    public EmploymentStatus Status { get; init; }
    public DateOnly HireDate { get; init; }
    public int ShiftsInPeriod { get; init; }
}

public record ReservationReportDto
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public int Total { get; init; }
    public int Confirmed { get; init; }
    public int Pending { get; init; }
    public int Cancelled { get; init; }
    public decimal TotalAmount { get; init; }
    public IReadOnlyList<ChartPointDto> ByDay { get; init; } = [];
    public IReadOnlyList<ReservationSummaryDto> Items { get; init; } = [];
}
