using AirportManagement.Core.Constants;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Enums;
using FluentValidation;

namespace AirportManagement.Application.Validators;

// =====================================================================
// SUNUCU TARAFI DOĞRULAMA (FluentValidation)
// Web veya WPF tarafında form kontrolü olsa bile, API'ye gelen HER istek
// burada tekrar doğrulanır. Hatalı istek → HTTP 400 + alan bazlı hata listesi.
// API'deki ValidationFilter bu sınıfları otomatik bulup çalıştırır.
// =====================================================================

internal static class Rules
{
    public const string NamePattern = @"^[\p{L}\s'\-\.]+$";
    public const string PassportPattern = @"^[A-Za-z0-9]{6,12}$";
    public const string PhonePattern = @"^\+?[0-9\s\-\(\)]{7,20}$";
    public const string IataPattern = @"^[A-Za-z]{3}$";
    public const string SeatPattern = @"^\d{1,2}[A-Ka-k]$";

    public static IRuleBuilderOptions<T, string> PersonName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(100).Matches(NamePattern).WithMessage("'{PropertyName}' yalnızca harf içermelidir.");

    public static IRuleBuilderOptions<T, string> StrongPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MinimumLength(8).MaximumLength(100)
            .Matches("[A-Z]").WithMessage("Parola en az bir büyük harf içermelidir.")
            .Matches("[a-z]").WithMessage("Parola en az bir küçük harf içermelidir.")
            .Matches("[0-9]").WithMessage("Parola en az bir rakam içermelidir.");
}

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public class RegisterPassengerRequestValidator : AbstractValidator<RegisterPassengerRequest>
{
    public RegisterPassengerRequestValidator()
    {
        RuleFor(x => x.FirstName).PersonName();
        RuleFor(x => x.LastName).PersonName();
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).StrongPassword();
        RuleFor(x => x.PhoneNumber).Matches(Rules.PhonePattern).When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));
        RuleFor(x => x.DateOfBirth).LessThan(DateOnly.FromDateTime(DateTime.Today)).WithMessage("Doğum tarihi bugünden önce olmalıdır.")
            .GreaterThan(new DateOnly(1900, 1, 1));
        RuleFor(x => x.Nationality).NotEmpty().MaximumLength(60);
        RuleFor(x => x.PassportNumber).NotEmpty().Matches(Rules.PassportPattern).WithMessage("Pasaport numarası 6-12 harf/rakam olmalıdır.");
        RuleFor(x => x.PassportExpiryDate).GreaterThan(DateOnly.FromDateTime(DateTime.Today)).WithMessage("Pasaportun süresi dolmuş.");
        RuleFor(x => x.AcceptPrivacyPolicy).Equal(true).WithMessage("Kayıt için KVKK aydınlatma metnini onaylamanız gerekir.");
    }
}

public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword).StrongPassword().NotEqual(x => x.CurrentPassword).WithMessage("Yeni parola eskisiyle aynı olamaz.");
    }
}

public class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Password).StrongPassword();
        RuleFor(x => x.Roles).NotEmpty().WithMessage("En az bir rol seçilmelidir.");
        RuleForEach(x => x.Roles).Must(r => Roles.All.Contains(r)).WithMessage("Geçersiz rol: {PropertyValue}");
    }
}

public class UpdateUserRolesRequestValidator : AbstractValidator<UpdateUserRolesRequest>
{
    public UpdateUserRolesRequestValidator()
    {
        RuleFor(x => x.Roles).NotEmpty();
        RuleForEach(x => x.Roles).Must(r => Roles.All.Contains(r)).WithMessage("Geçersiz rol: {PropertyValue}");
    }
}

public class AirportRequestValidator : AbstractValidator<AirportRequest>
{
    public AirportRequestValidator()
    {
        RuleFor(x => x.IataCode).NotEmpty().Matches(Rules.IataPattern).WithMessage("IATA kodu 3 harf olmalıdır.");
        RuleFor(x => x.IcaoCode).Length(4).When(x => !string.IsNullOrWhiteSpace(x.IcaoCode));
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Country).NotEmpty().MaximumLength(100);
        RuleFor(x => x.CountryCode).Matches("^[A-Za-z]{2}$").WithMessage("Ülke kodu 2 harf olmalıdır (ISO 3166).")
            .When(x => !string.IsNullOrWhiteSpace(x.CountryCode));
        RuleFor(x => x.Latitude).InclusiveBetween(-90.0, 90.0).When(x => x.Latitude.HasValue);
        RuleFor(x => x.Longitude).InclusiveBetween(-180.0, 180.0).When(x => x.Longitude.HasValue);
    }
}

public class AircraftRequestValidator : AbstractValidator<AircraftRequest>
{
    public AircraftRequestValidator()
    {
        RuleFor(x => x.RegistrationNumber).NotEmpty().MaximumLength(10).Matches(@"^[A-Za-z0-9\-]+$");
        RuleFor(x => x.Manufacturer).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Model).NotEmpty().MaximumLength(60);
        RuleFor(x => x.EconomySeats).InclusiveBetween(0, 600);
        RuleFor(x => x.BusinessSeats).InclusiveBetween(0, 100);
        RuleFor(x => x.FirstClassSeats).InclusiveBetween(0, 50);
        RuleFor(x => x).Must(x => x.EconomySeats + x.BusinessSeats + x.FirstClassSeats > 0)
            .WithName("Capacity").WithMessage("Uçağın en az bir koltuğu olmalıdır.");
        RuleFor(x => x.SeatsPerRow).InclusiveBetween(2, 10);
        RuleFor(x => x.ManufactureYear).InclusiveBetween(1970, DateTime.Today.Year);
        RuleFor(x => x.MaintenanceStatus).IsInEnum();
        RuleFor(x => x).Must(x => x.NextMaintenanceDate >= x.LastMaintenanceDate)
            .When(x => x.NextMaintenanceDate.HasValue && x.LastMaintenanceDate.HasValue)
            .WithName("NextMaintenanceDate").WithMessage("Sonraki bakım tarihi son bakımdan önce olamaz.");
    }
}

public class FlightRequestValidator : AbstractValidator<FlightRequest>
{
    public FlightRequestValidator()
    {
        RuleFor(x => x.FlightNumber).NotEmpty().MaximumLength(10).Matches(@"^[A-Za-z0-9 ]+$");
        RuleFor(x => x.Airline).NotEmpty().MaximumLength(80);
        RuleFor(x => x.DepartureAirportId).GreaterThan(0);
        RuleFor(x => x.ArrivalAirportId).GreaterThan(0)
            .NotEqual(x => x.DepartureAirportId).WithMessage("Kalkış ve varış havalimanı aynı olamaz.");
        RuleFor(x => x.ScheduledArrival).GreaterThan(x => x.ScheduledDeparture).WithMessage("Varış saati kalkıştan sonra olmalıdır.");
        RuleFor(x => x).Must(x => (x.ScheduledArrival - x.ScheduledDeparture).TotalHours <= 20)
            .WithName("ScheduledArrival").WithMessage("Uçuş süresi 20 saati geçemez.");
        RuleFor(x => x.AircraftId).GreaterThan(0);
        RuleFor(x => x.BasePrice).GreaterThan(0).LessThan(1_000_000);
        RuleFor(x => x.Status).Must(s => s is FlightStatus.Planned or FlightStatus.Scheduled)
            .WithMessage("Yeni uçuş yalnızca 'Planned' veya 'Scheduled' durumunda oluşturulabilir.");
    }
}

public class UpdateFlightStatusRequestValidator : AbstractValidator<UpdateFlightStatusRequest>
{
    public UpdateFlightStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.DelayMinutes).Must(m => m is >= 1 and <= 1440)
            .When(x => x.Status == FlightStatus.Delayed).WithMessage("Gecikme için 1-1440 dakika arası süre girilmelidir.");
        RuleFor(x => x.DelayReason).MaximumLength(300);
    }
}

public class PassengerRequestValidator : AbstractValidator<PassengerRequest>
{
    public PassengerRequestValidator()
    {
        RuleFor(x => x.FirstName).PersonName();
        RuleFor(x => x.LastName).PersonName();
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.PhoneNumber).Matches(Rules.PhonePattern).When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));
        RuleFor(x => x.DateOfBirth).LessThan(DateOnly.FromDateTime(DateTime.Today)).GreaterThan(new DateOnly(1900, 1, 1));
        RuleFor(x => x.Nationality).NotEmpty().MaximumLength(60);
        RuleFor(x => x.PassportNumber).NotEmpty().Matches(Rules.PassportPattern).WithMessage("Pasaport numarası 6-12 harf/rakam olmalıdır.");
        RuleFor(x => x.PassportExpiryDate).GreaterThan(x => x.DateOfBirth);
        RuleFor(x => x.Address).MaximumLength(300);
    }
}

public class CreateReservationRequestValidator : AbstractValidator<CreateReservationRequest>
{
    public CreateReservationRequestValidator()
    {
        RuleFor(x => x.FlightId).GreaterThan(0);
        RuleFor(x => x.PassengerId).GreaterThan(0);
        RuleFor(x => x.Passengers.Count).LessThanOrEqualTo(9).WithMessage("Bir rezervasyonda en fazla 9 yolcu olabilir.");
        RuleForEach(x => x.Passengers).ChildRules(p =>
        {
            p.RuleFor(x => x.PassengerId).GreaterThan(0);
            p.RuleFor(x => x.SeatClass).IsInEnum();
            p.RuleFor(x => x.SeatNumber).Matches(Rules.SeatPattern).When(x => !string.IsNullOrWhiteSpace(x.SeatNumber))
                .WithMessage("Koltuk numarası '12A' biçiminde olmalıdır.");
        });
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

public class UpdateReservationRequestValidator : AbstractValidator<UpdateReservationRequest>
{
    public UpdateReservationRequestValidator()
    {
        RuleFor(x => x.Notes).MaximumLength(500);
        RuleForEach(x => x.SeatChanges).ChildRules(s =>
        {
            s.RuleFor(x => x.TicketId).GreaterThan(0);
            s.RuleFor(x => x.SeatNumber).NotEmpty().Matches(Rules.SeatPattern);
        });
    }
}

public class CheckInRequestValidator : AbstractValidator<CheckInRequest>
{
    public CheckInRequestValidator()
    {
        RuleFor(x => x).Must(x => !string.IsNullOrWhiteSpace(x.TicketNumber)
                                  || (!string.IsNullOrWhiteSpace(x.PnrCode) && !string.IsNullOrWhiteSpace(x.LastName)))
            .WithName("PnrCode").WithMessage("PNR kodu ve soyad ya da bilet numarası girilmelidir.");
        RuleFor(x => x.PnrCode).Length(6).When(x => !string.IsNullOrWhiteSpace(x.PnrCode));
        RuleFor(x => x.PreferredSeat).Matches(Rules.SeatPattern).When(x => !string.IsNullOrWhiteSpace(x.PreferredSeat));
    }
}

public class CreatePaymentRequestValidator : AbstractValidator<CreatePaymentRequest>
{
    public CreatePaymentRequestValidator()
    {
        RuleFor(x => x.ReservationId).GreaterThan(0);
        RuleFor(x => x.Method).IsInEnum();
    }
}

public class RefundRequestValidator : AbstractValidator<RefundRequest>
{
    public RefundRequestValidator()
    {
        RuleFor(x => x.Amount).Must(a => a > 0).When(x => x.Amount.HasValue).WithMessage("İade tutarı 0'dan büyük olmalıdır.");
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(300);
    }
}

public class RegisterBaggageRequestValidator : AbstractValidator<RegisterBaggageRequest>
{
    public RegisterBaggageRequestValidator()
    {
        RuleFor(x => x.TicketId).GreaterThan(0);
        RuleFor(x => x.WeightKg).GreaterThan(0).LessThanOrEqualTo(50);
        RuleFor(x => x.Description).MaximumLength(200);
    }
}

public class UpdateBaggageStatusRequestValidator : AbstractValidator<UpdateBaggageStatusRequest>
{
    public UpdateBaggageStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Location).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Notes).MaximumLength(300);
    }
}

public class TerminalRequestValidator : AbstractValidator<TerminalRequest>
{
    public TerminalRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(5);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
    }
}

public class GateRequestValidator : AbstractValidator<GateRequest>
{
    public GateRequestValidator()
    {
        RuleFor(x => x.GateNumber).NotEmpty().MaximumLength(6).Matches(@"^[A-Za-z0-9]+$");
        RuleFor(x => x.TerminalId).GreaterThan(0);
        RuleFor(x => x.Status).IsInEnum();
    }
}

public class EmployeeRequestValidator : AbstractValidator<EmployeeRequest>
{
    public EmployeeRequestValidator()
    {
        RuleFor(x => x.EmployeeNumber).NotEmpty().MaximumLength(20);
        RuleFor(x => x.FirstName).PersonName();
        RuleFor(x => x.LastName).PersonName();
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.PhoneNumber).Matches(Rules.PhonePattern).When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));
        RuleFor(x => x.Position).NotEmpty().MaximumLength(100);
        RuleFor(x => x.HireDate).LessThanOrEqualTo(DateOnly.FromDateTime(DateTime.Today));
        RuleFor(x => x.Salary).GreaterThan(0).LessThan(10_000_000);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.DepartmentId).GreaterThan(0);
    }
}

public class DepartmentRequestValidator : AbstractValidator<DepartmentRequest>
{
    public DepartmentRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(300);
    }
}

public class ShiftRequestValidator : AbstractValidator<ShiftRequest>
{
    public ShiftRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50);
        RuleFor(x => x.EndTime).NotEqual(x => x.StartTime).WithMessage("Bitiş saati başlangıçla aynı olamaz.");
    }
}

public class AssignShiftRequestValidator : AbstractValidator<AssignShiftRequest>
{
    public AssignShiftRequestValidator()
    {
        RuleFor(x => x.EmployeeId).GreaterThan(0);
        RuleFor(x => x.ShiftId).GreaterThan(0);
        RuleFor(x => x.Notes).MaximumLength(200);
    }
}

public class CreateSecurityCheckRequestValidator : AbstractValidator<CreateSecurityCheckRequest>
{
    public CreateSecurityCheckRequestValidator()
    {
        RuleFor(x => x.CheckType).IsInEnum();
        RuleFor(x => x.PassengerId).NotNull().When(x => x.CheckType == SecurityCheckType.Passenger)
            .WithMessage("Yolcu kontrolünde yolcu seçilmelidir.");
        RuleFor(x => x.BaggageId).NotNull().When(x => x.CheckType == SecurityCheckType.Baggage)
            .WithMessage("Bagaj kontrolünde bagaj seçilmelidir.");
        RuleFor(x => x.EmployeeId).GreaterThan(0);
        RuleFor(x => x.Result).IsInEnum();
        RuleFor(x => x.Notes).NotEmpty().When(x => x.Result != SecurityCheckResult.Passed)
            .WithMessage("Başarısız veya elle aramada açıklama zorunludur.");
    }
}

public class CreateLostItemRequestValidator : AbstractValidator<CreateLostItemRequest>
{
    public CreateLostItemRequestValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Category).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Location).NotEmpty().MaximumLength(150);
        RuleFor(x => x.PassengerId).NotNull().When(x => x.Type == LostItemType.Lost)
            .WithMessage("Kayıp bildiriminde yolcu seçilmelidir.");
        RuleFor(x => x.ReportedAt).Must(d => d <= DateTime.Now.AddMinutes(5)).When(x => x.ReportedAt.HasValue)
            .WithMessage("Bildirim tarihi gelecekte olamaz.");
    }
}

public class CreateClaimRequestValidator : AbstractValidator<CreateClaimRequest>
{
    public CreateClaimRequestValidator()
    {
        RuleFor(x => x.LostItemId).GreaterThan(0);
        RuleFor(x => x.PassengerId).GreaterThan(0);
        RuleFor(x => x.ProofDescription).NotEmpty().MinimumLength(10).MaximumLength(500)
            .WithMessage("Eşyanın size ait olduğunu gösteren açıklama (en az 10 karakter) girin.");
    }
}

public class CreateNotificationRequestValidator : AbstractValidator<CreateNotificationRequest>
{
    public CreateNotificationRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Message).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.TargetRole).Must(r => r is null || Roles.All.Contains(r)).WithMessage("Geçersiz rol.");
    }
}

// ------------------------------ Değerlendirme / öneri-şikayet / asistan ------------------------------
public class CreateReviewRequestValidator : AbstractValidator<CreateReviewRequest>
{
    public CreateReviewRequestValidator()
    {
        RuleFor(x => x.Rating).InclusiveBetween(1, 5).WithMessage("Puan 1 ile 5 yıldız arasında olmalıdır.");
        RuleFor(x => x.Title).NotEmpty().WithMessage("Başlık zorunludur.").MaximumLength(120);
        RuleFor(x => x.Comment).NotEmpty().WithMessage("Yorum zorunludur.").MinimumLength(10).WithMessage("Yorum en az 10 karakter olmalıdır.").MaximumLength(2000);
        RuleFor(x => x.AuthorName).NotEmpty().WithMessage("Adınız zorunludur.").MaximumLength(100);
        RuleFor(x => x.AuthorEmail).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.AuthorEmail)).WithMessage("Geçerli bir e-posta adresi girin.");
        RuleFor(x => x.Category).MaximumLength(40);
    }
}

public class CreateFeedbackRequestValidator : AbstractValidator<CreateFeedbackRequest>
{
    public CreateFeedbackRequestValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Subject).NotEmpty().WithMessage("Konu zorunludur.").MaximumLength(150);
        RuleFor(x => x.Message).NotEmpty().WithMessage("Mesaj zorunludur.").MinimumLength(10).WithMessage("Mesaj en az 10 karakter olmalıdır.").MaximumLength(4000);
        RuleFor(x => x.Name).NotEmpty().WithMessage("Ad soyad zorunludur.").MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().WithMessage("E-posta zorunludur.").EmailAddress().WithMessage("Geçerli bir e-posta adresi girin.");
        RuleFor(x => x.PnrCode).Length(6).When(x => !string.IsNullOrWhiteSpace(x.PnrCode)).WithMessage("PNR 6 karakterdir.");
        RuleFor(x => x.AcceptPrivacyPolicy).Equal(true).WithMessage("Başvuru için KVKK aydınlatma metnini onaylamanız gerekir.");
    }
}

public class AssistantRequestValidator : AbstractValidator<AssistantRequest>
{
    public AssistantRequestValidator()
    {
        RuleFor(x => x.Messages).NotEmpty().WithMessage("Mesaj boş olamaz.").Must(m => m.Count <= 20).WithMessage("Konuşma çok uzun; yeni bir sohbet başlatın.");
        RuleForEach(x => x.Messages).ChildRules(m =>
        {
            m.RuleFor(x => x.Role).Must(r => r is "user" or "assistant");
            m.RuleFor(x => x.Content).NotEmpty().MaximumLength(1500).WithMessage("Mesaj en fazla 1500 karakter olabilir.");
        });
    }
}
