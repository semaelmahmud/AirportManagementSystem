using System.Text.Json;
using AirportManagement.Application.Common.Interfaces;
using AirportManagement.Core.Constants;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace AirportManagement.API.Infrastructure;

/// <summary>[Authorize(Roles = ...)] için hazır rol grupları.</summary>
public static class RoleGroups
{
    public const string Managers = Roles.Administrator + "," + Roles.AirportManager;
    public const string Staff = Roles.Administrator + "," + Roles.AirportManager + "," + Roles.CheckInOfficer + "," +
                                Roles.BaggageOfficer + "," + Roles.SecurityOfficer + "," + Roles.HRManager + "," + Roles.FinanceOfficer;
    public const string FrontDesk = Managers + "," + Roles.CheckInOfficer;
    public const string Baggage = Managers + "," + Roles.BaggageOfficer + "," + Roles.CheckInOfficer;
    public const string Security = Managers + "," + Roles.SecurityOfficer;
    public const string HumanResources = Managers + "," + Roles.HRManager;
    public const string Finance = Managers + "," + Roles.FinanceOfficer;
    public const string Reporting = Managers + "," + Roles.FinanceOfficer + "," + Roles.HRManager;
}

/// <summary>İsteği yapan kullanıcının JWT içindeki bilgileri.</summary>
public class CurrentUserService(IHttpContextAccessor accessor) : ICurrentUserService
{
    private System.Security.Claims.ClaimsPrincipal? User => accessor.HttpContext?.User;

    public int? UserId => int.TryParse(User?.FindFirst("sub")?.Value, out var id) ? id : null;
    public string? UserName => User?.FindFirst("email")?.Value;
    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
    public IReadOnlyList<string> Roles => User?.FindAll("role").Select(c => c.Value).ToList() ?? [];
    public bool IsInRole(string role) => User?.IsInRole(role) ?? false;

    public int? PassengerId => int.TryParse(User?.FindFirst("passenger_id")?.Value, out var id) ? id : null;
    public int? EmployeeId => int.TryParse(User?.FindFirst("employee_id")?.Value, out var id) ? id : null;
}

/// <summary>
/// MERKEZİ HATA YÖNETİMİ: Servislerin fırlattığı hataları uygun HTTP koduna çevirir.
/// Beklenmeyen hatalarda kullanıcıya iç ayrıntı (stack trace, SQL) GÖSTERİLMEZ; yalnızca loglanır.
/// </summary>
public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger, IHostEnvironment env)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            var (status, title) = ex switch
            {
                NotFoundException => (StatusCodes.Status404NotFound, "Kayıt bulunamadı"),
                ConflictException => (StatusCodes.Status409Conflict, "Çakışma"),
                BusinessRuleException => (StatusCodes.Status422UnprocessableEntity, "İşlem kurala aykırı"),
                ForbiddenAccessException => (StatusCodes.Status403Forbidden, "Yetkisiz işlem"),
                UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "Kimlik doğrulanamadı"),
                ValidationException => (StatusCodes.Status400BadRequest, "Geçersiz veri"),
                OperationCanceledException => (499, "İstek iptal edildi"),
                _ => (StatusCodes.Status500InternalServerError, "Beklenmeyen bir hata oluştu")
            };

            if (status == StatusCodes.Status500InternalServerError)
                logger.LogError(ex, "İşlenmeyen hata: {Path}", context.Request.Path);
            else
                logger.LogInformation("{Status} {Path}: {Message}", status, context.Request.Path, ex.Message);

            var response = new ApiErrorResponse
            {
                Status = status,
                Title = title,
                Detail = status == StatusCodes.Status500InternalServerError && !env.IsDevelopment()
                    ? "Lütfen daha sonra tekrar deneyin. Sorun devam ederse sistem yöneticisine başvurun."
                    : ex.Message,
                Errors = ex is ValidationException ve
                    ? ve.Errors.GroupBy(e => e.PropertyName).ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray())
                    : null,
                TraceId = context.TraceIdentifier
            };

            if (context.Response.HasStarted) throw;
            context.Response.Clear();
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsync(JsonSerializer.Serialize(response, Json));
        }
    }
}

/// <summary>
/// SUNUCU TARAFI DOĞRULAMA: Controller'a gelen her parametre için Application katmanındaki
/// FluentValidation doğrulayıcısını bulur ve çalıştırır. Hata varsa action hiç çalışmaz → HTTP 400.
/// </summary>
public class ValidationFilter(IServiceProvider services) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var errors = new Dictionary<string, string[]>();
        foreach (var argument in context.ActionArguments.Values.Where(a => a is not null))
        {
            var validatorType = typeof(IValidator<>).MakeGenericType(argument!.GetType());
            if (services.GetService(validatorType) is not IValidator validator) continue;

            var result = await validator.ValidateAsync(new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
            foreach (var group in result.Errors.GroupBy(e => e.PropertyName))
                errors[group.Key] = group.Select(e => e.ErrorMessage).ToArray();
        }

        if (errors.Count > 0)
        {
            context.Result = new BadRequestObjectResult(new ApiErrorResponse
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Geçersiz veri",
                Detail = "Lütfen işaretli alanları düzeltin.",
                Errors = errors,
                TraceId = context.HttpContext.TraceIdentifier
            });
            return;
        }
        await next();
    }
}

/// <summary>Havalimanı marka/kurulum ayarları (appsettings.json → "Airport"). Her müşteri kendi değerlerini girer.</summary>
public class AirportSettings
{
    public const string SectionName = "Airport";
    public string Name { get; set; } = "Airport Management";
    public string IataCode { get; set; } = "IST";
    public string City { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string SupportEmail { get; set; } = string.Empty;
    public string SupportPhone { get; set; } = string.Empty;
    public string Currency { get; set; } = "TRY";
    public string DefaultCulture { get; set; } = "tr-TR";
    /// <summary>Arayüz dilleri (web ve masaüstü). ar-SA sağdan sola (RTL) yazılır.</summary>
    public string[] SupportedCultures { get; set; } = [];
    /// <summary>Gösterimde seçilebilen para birimleri. Fiyatlar TRY saklanır, TCMB kuruyla çevrilir.</summary>
    public string[] SupportedCurrencies { get; set; } = [];
}
