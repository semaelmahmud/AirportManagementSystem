using AirportManagement.Application.Common.Interfaces;
using AirportManagement.Core.Interfaces.Services;
using AirportManagement.Infrastructure.Data;
using AirportManagement.Infrastructure.Data.Seed;
using AirportManagement.Infrastructure.Identity;
using AirportManagement.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AirportManagement.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Veritabanı, Identity, JWT ve dış servisleri kaydeder.
    /// Bağlantı bilgisi koddan değil yapılandırmadan okunur (appsettings / User Secrets / ortam değişkeni).
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection yapılandırılmamış.");

        services.AddDbContext<AirportDbContext>(options => options
            .UseSqlServer(connectionString, sql => sql.MigrationsAssembly(typeof(AirportDbContext).Assembly.FullName))
            // Soft delete filtresi + zorunlu ilişki uyarısı bilinçli bir tasarım; uyarıyı sustur
            .ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning)));

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<AirportDbContext>());

        // ASP.NET Core Identity: parolalar PBKDF2 ile hash'lenir, düz metin ASLA saklanmaz
        services.AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<AirportDbContext>();

        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.AddScoped<TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserManagementService, UserManagementService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IPaymentGateway, SimulatedPaymentGateway>();
        services.AddScoped<DbSeeder>();
        services.AddScoped<AirportDataImporter>();

        // Döviz kurları (TCMB) — 10 sn zaman aşımı; internet yoksa son kayıtlı kurlar kullanılır
        services.AddMemoryCache();
        services.AddHttpClient(TcmbCurrencyService.HttpClientName, c =>
        {
            c.Timeout = TimeSpan.FromSeconds(10);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("AirportManagementSystem/1.0");
        });
        services.AddScoped<ICurrencyService, TcmbCurrencyService>();

        // Gerçek hava trafiği (OpenSky Network) — anonim, kotalı; sonuçlar önbelleklenir
        services.AddHttpClient(OpenSkyLiveFlightService.HttpClientName, c =>
        {
            c.BaseAddress = new Uri(OpenSkyLiveFlightService.BaseUrl);
            c.Timeout = TimeSpan.FromSeconds(15);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("AirportManagementSystem/1.0");
        });
        services.AddScoped<ILiveFlightService, OpenSkyLiveFlightService>();

        // Yöneticiye anlık bildirim (panel + isteğe bağlı Telegram / e-posta) — kuyruk + arka plan gönderici
        services.AddSingleton<OwnerNotifier>();
        services.AddSingleton<IOwnerNotifier>(sp => sp.GetRequiredService<OwnerNotifier>());
        services.AddHostedService<OwnerNotificationSender>();
        services.AddHttpClient("telegram", c => c.Timeout = TimeSpan.FromSeconds(10));

        // Yardım asistanı (Claude API anahtarı varsa yapay zekâ, yoksa yerleşik bilgi bankası)
        services.AddHttpClient(AssistantService.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(30));
        services.AddScoped<IAssistantService, AssistantService>();

        // Tarife üretici (her açılışta + 12 saatte bir)
        services.AddScoped<FlightScheduleGenerator>();
        services.AddHostedService<FlightScheduleBackgroundService>();

        // Belgeler ve raporlar (DevExpress Reporting → PDF / Excel)
        services.AddScoped<ITicketDocumentService, AirportManagement.Infrastructure.Reports.TicketDocumentService>();
        services.AddScoped<IReportExportService, AirportManagement.Infrastructure.Reports.ReportExportService>();

        return services;
    }

    /// <summary>
    /// Uygulama açılırken: bekleyen migration'ları uygular ve başlangıç verisini ekler.
    /// Migration henüz oluşturulmamışsa açıklayıcı bir hata verir.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AirportDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<AirportDbContext>>();

        if (!db.Database.GetMigrations().Any())
            throw new InvalidOperationException(
                "Henüz migration yok. Package Manager Console'da Default project = AirportManagement.Infrastructure seçip " +
                "'Add-Migration InitialCreate' komutunu çalıştırın.");

        logger.LogInformation("Veritabanı migration'ları uygulanıyor...");
        await db.Database.MigrateAsync(ct);
        // Gerçek havalimanları (OurAirports) — referans veri, her ortamda yüklenir
        await scope.ServiceProvider.GetRequiredService<AirportDataImporter>().ImportAsync(ct);
        await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync(ct);
        // 100+ gerçek destinasyona 14 günlük tarife
        await scope.ServiceProvider.GetRequiredService<FlightScheduleGenerator>().EnsureScheduleAsync(ct);
    }
}
