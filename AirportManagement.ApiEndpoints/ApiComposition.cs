using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using AirportManagement.API.Controllers;
using AirportManagement.API.Infrastructure;
using AirportManagement.Application;
using AirportManagement.Application.Common.Interfaces;
using AirportManagement.Infrastructure;
using AirportManagement.Infrastructure.Data;
using AirportManagement.Infrastructure.Identity;
using AirportManagement.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace AirportManagement.API;

/// <summary>
/// API'nin tüm kurulumu tek yerde: hem ayrı API süreci (AirportManagement.API) hem de
/// web sitesiyle birleşik barındırma (AirportManagement.Web, Hosting:CombinedApi) aynı kodu kullanır.
/// </summary>
public static class ApiComposition
{
    /// <summary>İş katmanları, ayarlar, hız sınırı ve sağlık kontrolü.</summary>
    public static IServiceCollection AddAirportApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddApplication();                           // İş kuralları, doğrulama
        services.AddInfrastructure(configuration);           // SQL Server, Identity, JWT üretimi, dış servisler
        services.Configure<AirportSettings>(configuration.GetSection(AirportSettings.SectionName));
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<ValidationFilter>();

        // İstek sınırlama (kaba kuvvet ve kötüye kullanıma karşı)
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // Web sunucusu üzerinden gelen istekler gerçek istemci IP'sini X-Client-IP ile iletir; sınır kişi başına uygulanır
            static string Key(HttpContext c) => c.Request.Headers["X-Client-IP"].FirstOrDefault() ?? c.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(Key(context),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
            options.AddPolicy("public", context => RateLimitPartition.GetFixedWindowLimiter(Key(context),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1) }));
            options.AddPolicy("assistant", context => RateLimitPartition.GetFixedWindowLimiter(Key(context),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
        });

        // Sağlık kontrolü: /health (veritabanı bağlantısı dahil)
        services.AddHealthChecks().AddDbContextCheck<AirportDbContext>("database");
        return services;
    }

    /// <summary>API controller'larını MVC'ye ekler (enum'lar JSON'da metin olarak).</summary>
    public static IMvcBuilder AddAirportApiControllers(this IMvcBuilder mvc) =>
        mvc.AddApplicationPart(typeof(ApiControllerBase).Assembly)
           .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

    /// <summary>JWT Bearer kimlik doğrulaması.</summary>
    public static AuthenticationBuilder AddAirportJwt(this AuthenticationBuilder auth, IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();
        // Not: EF Core araçları (Add-Migration) uygulamayı "tasarım zamanında" başlatır; o sırada anahtar gerekmez.
        if (!EF.IsDesignTime && (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32))
            throw new InvalidOperationException("Jwt:Key en az 32 karakter olmalı. Geliştirmede appsettings.Development.json, üretimde ortam değişkeni (Jwt__Key) kullanın.");

        return auth.AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.MapInboundClaims = false;   // "sub", "role" gibi kısa claim adlarını olduğu gibi kullan
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwt.Issuer,
                ValidateAudience = true,
                ValidAudience = jwt.Audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key.Length > 0 ? jwt.Key : new string('x', 32))),
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromMinutes(1),
                NameClaimType = AppClaims.Name,
                RoleClaimType = AppClaims.Role
            };
            // Pasifleştirilen kullanıcının elindeki token, süresi dolmadan da geçersiz olsun
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<AppUser>>();
                    var userId = context.Principal?.FindFirst(AppClaims.UserId)?.Value;
                    var user = userId is null ? null : await userManager.FindByIdAsync(userId);
                    if (user is null || !user.IsActive) context.Fail("Hesap pasif veya bulunamadı.");
                }
            };
        });
    }

    /// <summary>API isteklerine özel ara katmanlar: merkezi hata yönetimi + dil (Accept-Language).</summary>
    public static IApplicationBuilder UseAirportApiErrorsAndCulture(this IApplicationBuilder app, IConfiguration configuration)
    {
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        var cultures = configuration.GetSection("Airport:SupportedCultures").Get<string[]>()
                       ?? ["tr-TR", "en-GB", "ar-SA", "es-ES", "it-IT", "fr-FR", "ru-RU", "de-DE", "nl-NL", "ko-KR"];
        app.UseRequestLocalization(o => o.SetDefaultCulture(cultures[0]).AddSupportedCultures(cultures).AddSupportedUICultures(cultures));
        return app;
    }

    public static bool IsApiRequest(this HttpContext context) =>
        context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/health");
}
