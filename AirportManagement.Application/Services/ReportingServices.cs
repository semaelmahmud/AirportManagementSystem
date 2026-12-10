using System.Globalization;
using AirportManagement.Application.Common;
using AirportManagement.Application.Common.Interfaces;
using AirportManagement.Application.Mappings;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Enums;
using AirportManagement.Core.Interfaces.Services;
using Microsoft.EntityFrameworkCore;

namespace AirportManagement.Application.Services;

// =====================================================================
// DASHBOARD VE RAPORLAR
// Not: Bazı gruplamalar (gün/ay) veritabanından ham veri çekildikten sonra
// bellekte yapılır. Bu, farklı SQL sürümlerinde çeviri sorunlarını önler ve
// üniversite projesi veri hacmi için performans açısından yeterlidir.
// =====================================================================

public class DashboardService(IApplicationDbContext db) : IDashboardService
{
    private static readonly CultureInfo Tr = new("tr-TR");

    public async Task<DashboardDto> GetAsync(CancellationToken ct = default)
    {
        var now = DateTime.Now;
        var today = now.Date;
        var tomorrow = today.AddDays(1);
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var weekStart = today.AddDays(-6);
        var yearStart = new DateTime(today.Year, 1, 1);

        var todayFlights = await db.Flights.AsNoTracking()
            .Where(f => f.ScheduledDeparture >= today && f.ScheduledDeparture < tomorrow)
            .Select(f => f.Status).ToListAsync(ct);

        var payments = await db.Payments.AsNoTracking()
            .Where(p => p.PaidAt != null && p.PaidAt >= yearStart)
            .Select(p => new { PaidAt = p.PaidAt!.Value, Net = p.Amount - p.RefundedAmount })
            .ToListAsync(ct);

        var passengersByDay = await db.Tickets.AsNoTracking()
            .Where(t => t.Flight.ScheduledDeparture >= weekStart && t.Flight.ScheduledDeparture < tomorrow
                        && t.Status != TicketStatus.Cancelled && t.Status != TicketStatus.Refunded)
            .Select(t => t.Flight.ScheduledDeparture)
            .ToListAsync(ct);

        var baggageStatuses = await db.Baggages.AsNoTracking().Select(b => b.Status).ToListAsync(ct);

        return new DashboardDto
        {
            TotalPassengers = await db.Passengers.CountAsync(ct),
            TodayFlights = todayFlights.Count,
            ActiveFlights = await db.Flights.CountAsync(f => f.Status == FlightStatus.Boarding || f.Status == FlightStatus.Departed, ct),
            DelayedFlights = todayFlights.Count(s => s == FlightStatus.Delayed),
            CancelledFlightsToday = todayFlights.Count(s => s == FlightStatus.Cancelled),
            TotalEmployees = await db.Employees.CountAsync(e => e.Status == EmploymentStatus.Active, ct),
            BaggageInProcess = baggageStatuses.Count(s => s is BaggageStatus.CheckedIn or BaggageStatus.SecurityChecked or BaggageStatus.Loaded or BaggageStatus.InTransit),
            LostBaggage = baggageStatuses.Count(s => s == BaggageStatus.Lost),
            TodayRevenue = payments.Where(p => p.PaidAt >= today).Sum(p => p.Net),
            MonthRevenue = payments.Where(p => p.PaidAt >= monthStart).Sum(p => p.Net),

            PassengersLast7Days = Enumerable.Range(0, 7).Select(i => weekStart.AddDays(i))
                .Select(d => new ChartPointDto(d.ToString("ddd", Tr), passengersByDay.Count(x => x.Date == d))).ToList(),
            FlightStatusBreakdown = todayFlights.GroupBy(s => s)
                .Select(g => new ChartPointDto(g.Key.ToString(), g.Count())).ToList(),
            MonthlyRevenue = Enumerable.Range(1, 12)
                .Select(m => new ChartPointDto(Tr.DateTimeFormat.GetAbbreviatedMonthName(m),
                    payments.Where(p => p.PaidAt.Month == m).Sum(p => p.Net))).ToList(),
            BaggageStatusBreakdown = baggageStatuses.GroupBy(s => s)
                .Select(g => new ChartPointDto(g.Key.ToString(), g.Count())).ToList(),
            UpcomingFlights = await db.Flights.AsNoTracking()
                .Where(f => f.ScheduledDeparture >= now.AddHours(-1) && f.Status != FlightStatus.Arrived && f.Status != FlightStatus.Departed)
                .OrderBy(f => f.ScheduledDeparture).Take(8).Select(FlightMappings.ToDto).ToListAsync(ct),
            RecentNotifications = await db.Notifications.AsNoTracking()
                .Where(n => n.UserId == null)
                .OrderByDescending(n => n.CreatedAt).Take(6).Select(OperationMappings.NotificationToDto).ToListAsync(ct),
            UnreadNotifications = await db.Notifications.CountAsync(n => n.UserId == null && !n.IsRead, ct)
        };
    }
}

public class ReportService(IApplicationDbContext db) : IReportService
{
    private static (DateTime start, DateTime end) Range(DateOnly from, DateOnly to) =>
        (from.ToDateTime(TimeOnly.MinValue), to.ToDateTime(TimeOnly.MinValue).AddDays(1));

    private IQueryable<FlightReportRowDto> FlightRows(DateTime start, DateTime end) =>
        db.Flights.AsNoTracking()
            .Where(f => f.ScheduledDeparture >= start && f.ScheduledDeparture < end)
            .OrderBy(f => f.ScheduledDeparture)
            .Select(f => new FlightReportRowDto
            {
                FlightNumber = f.FlightNumber,
                Route = f.DepartureAirport.IataCode + " → " + f.ArrivalAirport.IataCode,
                ScheduledDeparture = f.ScheduledDeparture,
                Status = f.Status,
                Capacity = f.Aircraft.Capacity,
                PassengerCount = f.Tickets.Count(t => t.Status != TicketStatus.Cancelled && t.Status != TicketStatus.Refunded),
                DelayMinutes = f.DelayMinutes,
                GateNumber = f.Gate != null ? f.Gate.GateNumber : null
            });

    public async Task<DailyFlightReportDto> GetDailyFlightReportAsync(DateOnly date, CancellationToken ct = default)
    {
        var (start, end) = Range(date, date);
        var rows = await FlightRows(start, end).ToListAsync(ct);
        return new DailyFlightReportDto
        {
            Date = date,
            TotalFlights = rows.Count,
            Departed = rows.Count(r => r.Status is FlightStatus.Departed or FlightStatus.Arrived),
            Delayed = rows.Count(r => r.Status == FlightStatus.Delayed || r.DelayMinutes > 0),
            Cancelled = rows.Count(r => r.Status == FlightStatus.Cancelled),
            TotalPassengers = rows.Sum(r => r.PassengerCount),
            Rows = rows
        };
    }

    public async Task<MonthlyFlightReportDto> GetMonthlyFlightReportAsync(int year, int month, CancellationToken ct = default)
    {
        var from = new DateOnly(year, month, 1);
        var to = from.AddMonths(1).AddDays(-1);
        var (start, end) = Range(from, to);
        var rows = await FlightRows(start, end).ToListAsync(ct);
        var operated = rows.Where(r => r.Status != FlightStatus.Cancelled).ToList();

        return new MonthlyFlightReportDto
        {
            Year = year,
            Month = month,
            TotalFlights = rows.Count,
            Delayed = rows.Count(r => r.DelayMinutes > 0 || r.Status == FlightStatus.Delayed),
            Cancelled = rows.Count(r => r.Status == FlightStatus.Cancelled),
            TotalPassengers = operated.Sum(r => r.PassengerCount),
            AverageLoadFactor = operated.Count == 0 ? 0 : Math.Round(operated.Average(r => r.LoadFactor), 1),
            FlightsPerDay = Enumerable.Range(1, to.Day)
                .Select(d => new ChartPointDto(d.ToString(), rows.Count(r => r.ScheduledDeparture.Day == d))).ToList(),
            TopRoutes = rows.GroupBy(r => r.Route).OrderByDescending(g => g.Count()).Take(5)
                .Select(g => new ChartPointDto(g.Key, g.Count())).ToList()
        };
    }

    public async Task<IReadOnlyList<PassengerReportRowDto>> GetPassengerReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var (start, end) = Range(from, to);
        var rows = await db.Passengers.AsNoTracking()
            .Select(p => new PassengerReportRowDto
            {
                PassengerId = p.Id,
                FullName = p.FirstName + " " + p.LastName,
                Nationality = p.Nationality,
                ReservationCount = p.Reservations.Count(r => r.ReservationDate >= start && r.ReservationDate < end),
                TicketCount = p.Tickets.Count(t => t.Flight.ScheduledDeparture >= start && t.Flight.ScheduledDeparture < end
                                                   && t.Status != TicketStatus.Cancelled),
                TotalSpent = p.Reservations.Where(r => r.ReservationDate >= start && r.ReservationDate < end)
                    .SelectMany(r => r.Payments).Sum(pay => pay.Amount - pay.RefundedAmount)
            })
            .ToListAsync(ct);
        // Filtre ve sıralama bellekte: projeksiyondaki hesaplanmış alanlar üzerinden
        return rows.Where(r => r.ReservationCount > 0 || r.TicketCount > 0)
                   .OrderByDescending(r => r.TotalSpent).ToList();
    }

    public async Task<RevenueReportDto> GetRevenueReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var (start, end) = Range(from, to);
        var payments = await db.Payments.AsNoTracking()
            .Where(p => p.PaidAt != null && p.PaidAt >= start && p.PaidAt < end)
            .Select(p => new { PaidAt = p.PaidAt!.Value, p.Amount, p.RefundedAmount, p.Method })
            .ToListAsync(ct);

        var days = (to.DayNumber - from.DayNumber) + 1;
        return new RevenueReportDto
        {
            From = from,
            To = to,
            Gross = payments.Sum(p => p.Amount),
            Refunds = payments.Sum(p => p.RefundedAmount),
            PaymentCount = payments.Count,
            ByDay = Enumerable.Range(0, Math.Min(days, 366)).Select(i => from.AddDays(i))
                .Select(d => new ChartPointDto(d.ToString("dd.MM"), payments.Where(p => DateOnly.FromDateTime(p.PaidAt) == d).Sum(p => p.Amount - p.RefundedAmount)))
                .ToList(),
            ByMethod = payments.GroupBy(p => p.Method)
                .Select(g => new ChartPointDto(g.Key.ToString(), g.Sum(p => p.Amount - p.RefundedAmount))).ToList()
        };
    }

    public async Task<BaggageReportDto> GetBaggageReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var (start, end) = Range(from, to);
        var q = db.Baggages.AsNoTracking().Where(b => b.CreatedAt >= start && b.CreatedAt < end);
        var stats = await q.Select(b => new { b.Status, b.WeightKg }).ToListAsync(ct);
        return new BaggageReportDto
        {
            Total = stats.Count,
            TotalWeightKg = stats.Sum(s => s.WeightKg),
            AverageWeightKg = stats.Count == 0 ? 0 : Math.Round(stats.Average(s => s.WeightKg), 1),
            ByStatus = stats.GroupBy(s => s.Status).Select(g => new ChartPointDto(g.Key.ToString(), g.Count())).ToList(),
            LostOrDamaged = await q.Where(b => b.Status == BaggageStatus.Lost || b.Status == BaggageStatus.Damaged)
                .OrderByDescending(b => b.CreatedAt).Select(BaggageMappings.ToListDto).ToListAsync(ct)
        };
    }

    public async Task<IReadOnlyList<EmployeeReportRowDto>> GetEmployeeReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default) =>
        await db.Employees.AsNoTracking()
            .OrderBy(e => e.Department.Name).ThenBy(e => e.LastName)
            .Select(e => new EmployeeReportRowDto
            {
                EmployeeNumber = e.EmployeeNumber,
                FullName = e.FirstName + " " + e.LastName,
                DepartmentName = e.Department.Name,
                Position = e.Position,
                Status = e.Status,
                HireDate = e.HireDate,
                ShiftsInPeriod = e.ShiftAssignments.Count(s => s.WorkDate >= from && s.WorkDate <= to)
            }).ToListAsync(ct);

    public async Task<ReservationReportDto> GetReservationReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var (start, end) = Range(from, to);
        var q = db.Reservations.AsNoTracking().Where(r => r.ReservationDate >= start && r.ReservationDate < end);
        var raw = await q.Select(r => new { r.ReservationDate, r.Status, r.TotalAmount }).ToListAsync(ct);
        var days = (to.DayNumber - from.DayNumber) + 1;

        return new ReservationReportDto
        {
            From = from,
            To = to,
            Total = raw.Count,
            Confirmed = raw.Count(r => r.Status is ReservationStatus.Confirmed or ReservationStatus.Completed),
            Pending = raw.Count(r => r.Status == ReservationStatus.Pending),
            Cancelled = raw.Count(r => r.Status == ReservationStatus.Cancelled),
            TotalAmount = raw.Where(r => r.Status != ReservationStatus.Cancelled).Sum(r => r.TotalAmount),
            ByDay = Enumerable.Range(0, Math.Min(days, 366)).Select(i => from.AddDays(i))
                .Select(d => new ChartPointDto(d.ToString("dd.MM"), raw.Count(r => DateOnly.FromDateTime(r.ReservationDate) == d))).ToList(),
            Items = await q.OrderByDescending(r => r.ReservationDate).Take(500).Select(ReservationMappings.ToSummary).ToListAsync(ct)
        };
    }
}
