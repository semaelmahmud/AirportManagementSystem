using System.Globalization;
using AirportManagement.Application.Services;
using AirportManagement.Core.Interfaces.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace AirportManagement.Application;

/// <summary>
/// Application katmanının servislerini Dependency Injection (DI) kabına kaydeder.
/// API'nin Program.cs dosyasında tek satırla çağrılır: builder.Services.AddApplication();
///
/// "Scoped" = her HTTP isteği için bir örnek oluşturulur (DbContext ile aynı ömür).
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Doğrulama mesajları Türkçe
        ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("tr");
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.AddScoped<IAirportService, AirportService>();
        services.AddScoped<IAircraftService, AircraftService>();
        services.AddScoped<IPassengerService, PassengerService>();
        services.AddScoped<IFlightService, FlightService>();
        services.AddScoped<IItineraryService, ItineraryService>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<IFeedbackService, FeedbackService>();
        services.AddScoped<IActivityService, ActivityService>();
        services.AddScoped<IReservationService, ReservationService>();
        services.AddScoped<ITicketService, TicketService>();
        services.AddScoped<ICheckInService, CheckInService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IBaggageService, BaggageService>();
        services.AddScoped<ITerminalService, TerminalService>();
        services.AddScoped<IEmployeeService, EmployeeService>();
        services.AddScoped<ISecurityService, SecurityService>();
        services.AddScoped<ILostItemService, LostItemService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IReportService, ReportService>();

        return services;
    }
}
