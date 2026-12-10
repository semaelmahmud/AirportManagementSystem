using AirportManagement.Core.DTOs;
using AirportManagement.Core.Enums;

namespace AirportManagement.Core.Interfaces.Services;

// =====================================================================
// SERVİS SÖZLEŞMELERİ (INTERFACE)
// Controller'lar somut sınıfları değil bu arayüzleri tanır.
// Faydası: Test yazarken sahte (mock) servis kullanılabilir,
// gerçek uygulama değişse bile controller kodu değişmez.
// Uygulamaları: Application/Services (iş kuralları) ve
//               Infrastructure/Services (Identity, JWT, audit).
// =====================================================================

public interface IAuthService
{
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<AuthResponse> RegisterPassengerAsync(RegisterPassengerRequest request, CancellationToken ct = default);
    Task ChangePasswordAsync(int userId, ChangePasswordRequest request, CancellationToken ct = default);
    Task<UserDto> GetUserAsync(int userId, CancellationToken ct = default);
}

public interface IUserManagementService
{
    Task<IReadOnlyList<UserDto>> GetUsersAsync(string? search, CancellationToken ct = default);
    Task<UserDto> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default);
    Task<UserDto> UpdateRolesAsync(int userId, UpdateUserRolesRequest request, CancellationToken ct = default);
    Task<UserDto> SetActiveAsync(int userId, bool isActive, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetRolesAsync(CancellationToken ct = default);
}

public interface IAuditService
{
    Task LogAsync(string action, string entityName, string? entityId, string? details = null, CancellationToken ct = default);
    Task<PagedResult<AuditLogDto>> GetLogsAsync(string? search, int page, int pageSize, CancellationToken ct = default);
}

public interface IAirportService
{
    /// <summary>Havalimanı listesi. search: IATA, şehir, ad veya ülke içinde arar; take: en fazla kaç kayıt.</summary>
    Task<IReadOnlyList<AirportDto>> GetAllAsync(string? search = null, int? take = null, CancellationToken ct = default);
    /// <summary>İki havalimanı arasındaki büyük daire mesafesi (km).</summary>
    Task<double?> GetDistanceKmAsync(string fromIata, string toIata, CancellationToken ct = default);
    Task<AirportDto> CreateAsync(AirportRequest request, CancellationToken ct = default);
    Task<AirportDto> UpdateAsync(int id, AirportRequest request, CancellationToken ct = default);
}

public interface IFlightService
{
    Task<PagedResult<FlightDto>> SearchAsync(FlightSearchQuery query, CancellationToken ct = default);
    Task<FlightDto> GetByIdAsync(int id, CancellationToken ct = default);
    Task<FlightDto> CreateAsync(FlightRequest request, CancellationToken ct = default);
    Task<FlightDto> UpdateAsync(int id, FlightRequest request, CancellationToken ct = default);
    Task<FlightDto> UpdateStatusAsync(int id, UpdateFlightStatusRequest request, CancellationToken ct = default);
    Task<FlightDto> AssignGateAsync(int id, int gateId, CancellationToken ct = default);
    Task CancelAsync(int id, string? reason, CancellationToken ct = default);
    Task<SeatMapDto> GetSeatMapAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<TicketDto>> GetPassengerManifestAsync(int id, CancellationToken ct = default);
}

public interface IAircraftService
{
    Task<IReadOnlyList<AircraftDto>> GetAllAsync(string? search, CancellationToken ct = default);
    Task<AircraftDto> GetByIdAsync(int id, CancellationToken ct = default);
    Task<AircraftDto> CreateAsync(AircraftRequest request, CancellationToken ct = default);
    Task<AircraftDto> UpdateAsync(int id, AircraftRequest request, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
}

public interface IPassengerService
{
    Task<PagedResult<PassengerDto>> SearchAsync(string? search, int page, int pageSize, CancellationToken ct = default);
    Task<PassengerDto> GetByIdAsync(int id, CancellationToken ct = default);
    Task<PassengerDto?> GetByUserIdAsync(int userId, CancellationToken ct = default);
    Task<PassengerDto> CreateAsync(PassengerRequest request, CancellationToken ct = default);
    Task<PassengerDto> UpdateAsync(int id, PassengerRequest request, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
    Task<PassengerHistoryDto> GetHistoryAsync(int id, CancellationToken ct = default);
}

public interface IReservationService
{
    Task<PagedResult<ReservationSummaryDto>> SearchAsync(string? search, ReservationStatus? status, int page, int pageSize, CancellationToken ct = default);
    Task<ReservationDto> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ReservationDto> GetByPnrAsync(string pnr, CancellationToken ct = default);
    Task<IReadOnlyList<ReservationSummaryDto>> GetByPassengerAsync(int passengerId, CancellationToken ct = default);
    Task<ReservationDto> CreateAsync(CreateReservationRequest request, CancellationToken ct = default);
    Task<ReservationDto> UpdateAsync(int id, UpdateReservationRequest request, CancellationToken ct = default);
    Task<ReservationDto> CancelAsync(int id, string? reason, CancellationToken ct = default);
}

public interface ITicketService
{
    Task<PagedResult<TicketDto>> SearchAsync(string? search, int? flightId, int page, int pageSize, CancellationToken ct = default);
    Task<TicketDto> GetByNumberAsync(string ticketNumber, CancellationToken ct = default);
    Task<IReadOnlyList<TicketDto>> GetByPassengerAsync(int passengerId, CancellationToken ct = default);
}

public interface ICheckInService
{
    /// <summary>PNR + soyad ya da bilet numarasıyla, check-in yapılabilecek biletleri bulur (bilet doğrulama).</summary>
    Task<IReadOnlyList<TicketDto>> FindTicketsAsync(CheckInRequest request, CancellationToken ct = default);
    Task<BoardingPassDto> CheckInAsync(CheckInRequest request, int? employeeId, CancellationToken ct = default);
    Task<BoardingPassDto> GetBoardingPassAsync(string boardingPassNumber, CancellationToken ct = default);
    Task<IReadOnlyList<BoardingPassDto>> GetByFlightAsync(int flightId, CancellationToken ct = default);
}

public interface IBaggageService
{
    Task<PagedResult<BaggageDto>> SearchAsync(string? search, BaggageStatus? status, int? flightId, int page, int pageSize, CancellationToken ct = default);
    Task<BaggageDto> GetByTrackingNumberAsync(string trackingNumber, CancellationToken ct = default);
    Task<BaggageDto> RegisterAsync(RegisterBaggageRequest request, int? employeeId, CancellationToken ct = default);
    Task<BaggageDto> UpdateStatusAsync(int id, UpdateBaggageStatusRequest request, int? employeeId, CancellationToken ct = default);
}

public interface ITerminalService
{
    Task<IReadOnlyList<TerminalDto>> GetTerminalsAsync(CancellationToken ct = default);
    Task<TerminalDto> CreateTerminalAsync(TerminalRequest request, CancellationToken ct = default);
    Task<TerminalDto> UpdateTerminalAsync(int id, TerminalRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<GateDto>> GetGatesAsync(int? terminalId, CancellationToken ct = default);
    Task<GateDto> CreateGateAsync(GateRequest request, CancellationToken ct = default);
    Task<GateDto> UpdateGateAsync(int id, GateRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<FlightDto>> GetGateScheduleAsync(int gateId, DateOnly date, CancellationToken ct = default);
}

public interface IEmployeeService
{
    Task<PagedResult<EmployeeDto>> SearchAsync(string? search, int? departmentId, EmploymentStatus? status, int page, int pageSize, CancellationToken ct = default);
    Task<EmployeeDto> GetByIdAsync(int id, CancellationToken ct = default);
    Task<EmployeeDto> CreateAsync(EmployeeRequest request, CancellationToken ct = default);
    Task<EmployeeDto> UpdateAsync(int id, EmployeeRequest request, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync(CancellationToken ct = default);
    Task<DepartmentDto> CreateDepartmentAsync(DepartmentRequest request, CancellationToken ct = default);
    Task<DepartmentDto> UpdateDepartmentAsync(int id, DepartmentRequest request, CancellationToken ct = default);

    Task<IReadOnlyList<ShiftDto>> GetShiftsAsync(CancellationToken ct = default);
    Task<ShiftDto> CreateShiftAsync(ShiftRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<EmployeeShiftDto>> GetScheduleAsync(DateOnly from, DateOnly to, int? employeeId, CancellationToken ct = default);
    Task<EmployeeShiftDto> AssignShiftAsync(AssignShiftRequest request, CancellationToken ct = default);
    Task RemoveShiftAssignmentAsync(int assignmentId, CancellationToken ct = default);
}

public interface ISecurityService
{
    Task<PagedResult<SecurityCheckDto>> SearchAsync(int? flightId, SecurityCheckResult? result, DateOnly? date, int page, int pageSize, CancellationToken ct = default);
    Task<SecurityCheckDto> CreateAsync(CreateSecurityCheckRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<SecurityCheckDto>> GetPassengerHistoryAsync(int passengerId, CancellationToken ct = default);
}

public interface ILostItemService
{
    Task<PagedResult<LostItemDto>> SearchAsync(string? search, LostItemType? type, LostItemStatus? status, int page, int pageSize, CancellationToken ct = default);
    Task<LostItemDto> GetByIdAsync(int id, CancellationToken ct = default);
    Task<LostItemDto> CreateAsync(CreateLostItemRequest request, CancellationToken ct = default);
    Task<LostItemDto> UpdateStatusAsync(int id, UpdateLostItemStatusRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<LostItemClaimDto>> GetClaimsAsync(int? lostItemId, ClaimStatus? status, CancellationToken ct = default);
    Task<LostItemClaimDto> CreateClaimAsync(CreateClaimRequest request, CancellationToken ct = default);
    Task<LostItemClaimDto> ResolveClaimAsync(int claimId, ResolveClaimRequest request, CancellationToken ct = default);
}

public interface IPaymentService
{
    Task<PagedResult<PaymentDto>> SearchAsync(string? search, PaymentStatus? status, DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<PaymentDto>> GetByReservationAsync(int reservationId, CancellationToken ct = default);
    Task<PaymentDto> PayAsync(CreatePaymentRequest request, CancellationToken ct = default);
    Task<PaymentDto> RefundAsync(int paymentId, RefundRequest request, CancellationToken ct = default);
}

public interface INotificationService
{
    Task<IReadOnlyList<NotificationDto>> GetForUserAsync(int userId, IEnumerable<string> roles, bool unreadOnly, CancellationToken ct = default);
    Task<NotificationDto> CreateAsync(CreateNotificationRequest request, CancellationToken ct = default);
    Task MarkAsReadAsync(int id, CancellationToken ct = default);
    Task MarkAllAsReadAsync(int userId, IEnumerable<string> roles, CancellationToken ct = default);
}

public interface IDashboardService
{
    Task<DashboardDto> GetAsync(CancellationToken ct = default);
}

public interface IReportService
{
    Task<DailyFlightReportDto> GetDailyFlightReportAsync(DateOnly date, CancellationToken ct = default);
    Task<MonthlyFlightReportDto> GetMonthlyFlightReportAsync(int year, int month, CancellationToken ct = default);
    Task<IReadOnlyList<PassengerReportRowDto>> GetPassengerReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
    Task<RevenueReportDto> GetRevenueReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
    Task<BaggageReportDto> GetBaggageReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
    Task<IReadOnlyList<EmployeeReportRowDto>> GetEmployeeReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
    Task<ReservationReportDto> GetReservationReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
}

/// <summary>Döviz kurları ve para birimi çevirisi (TCMB). Fiyatlar TRY saklanır, gösterimde çevrilir.</summary>
public interface ICurrencyService
{
    /// <summary>Desteklenen para birimleri (TRY dahil).</summary>
    IReadOnlyList<string> SupportedCurrencies { get; }
    Task<CurrencyRatesDto> GetRatesAsync(CancellationToken ct = default);
    Task<CurrencyConversionDto> ConvertAsync(decimal amount, string from, string to, CancellationToken ct = default);
}

/// <summary>Yolculuk arama: direkt uçuşlar + ev havalimanı (IST) aktarmalı bağlantılar.</summary>
public interface IItineraryService
{
    Task<IReadOnlyList<ItineraryDto>> SearchAsync(string from, string to, DateOnly date, CancellationToken ct = default);
}

/// <summary>Yolcu belgeleri (PDF): e-bilet / seyahat makbuzu ve biniş kartı. DevExpress Reporting ile üretilir.</summary>
public interface ITicketDocumentService
{
    Task<byte[]> ETicketPdfAsync(string pnr, CancellationToken ct = default);
    Task<byte[]> BoardingPassPdfAsync(string boardingPassNumber, CancellationToken ct = default);
}

/// <summary>Tablo raporlarının PDF / Excel (xlsx) çıktısı (DevExpress Reporting).</summary>
public interface IReportExportService
{
    /// <param name="report">daily, passengers, revenue, employees, reservations, baggage</param>
    /// <param name="format">pdf veya xlsx</param>
    Task<(byte[] Content, string ContentType, string FileName)> ExportAsync(string report, string format, DateOnly from, DateOnly to, CancellationToken ct = default);
}

/// <summary>
/// Gerçek, canlı hava trafiği verisi (OpenSky Network, ücretsiz ve herkese açık ADS-B ağı).
/// Bilet satışı sistemin kendi tarifesiyle yapılır; bu servis gerçek dünyadaki uçuşları gösterir.
/// </summary>
public interface ILiveFlightService
{
    /// <summary>Havalimanı çevresindeki (yarıçap km) gerçek uçaklar — ~1 dk gecikmeli.</summary>
    Task<LiveAirspaceDto> GetAirspaceAsync(string airportIata, double radiusKm, CancellationToken ct = default);
    /// <summary>Havalimanının gerçek kalkış/varışları. OpenSky uçuş kayıtları gece işlenir; bu yüzden önceki günün verisidir.</summary>
    Task<LiveBoardDto> GetBoardAsync(string airportIata, CancellationToken ct = default);
}

/// <summary>Yolcu değerlendirmeleri (yıldız + yorum) ve moderasyon.</summary>
public interface IReviewService
{
    Task<ReviewSummaryDto> GetPublicAsync(int take, CancellationToken ct = default);
    Task<PagedResult<ReviewDto>> SearchAsync(ReviewStatus? status, int page, int pageSize, CancellationToken ct = default);
    Task<ReviewDto> CreateAsync(CreateReviewRequest request, int? userId, CancellationToken ct = default);
    Task<ReviewDto> ModerateAsync(int id, ModerateReviewRequest request, CancellationToken ct = default);
}

/// <summary>Öneri / şikayet / teşekkür / soru başvuruları.</summary>
public interface IFeedbackService
{
    Task<FeedbackDto> CreateAsync(CreateFeedbackRequest request, int? userId, CancellationToken ct = default);
    /// <summary>Başvuru sahibinin takip numarası + e-posta ile durumu sorgulaması.</summary>
    Task<FeedbackDto> TrackAsync(string referenceNumber, string email, CancellationToken ct = default);
    Task<PagedResult<FeedbackDto>> SearchAsync(FeedbackType? type, FeedbackStatus? status, int page, int pageSize, CancellationToken ct = default);
    Task<FeedbackDto> RespondAsync(int id, RespondFeedbackRequest request, string respondedBy, CancellationToken ct = default);
}

/// <summary>Ziyaret ve oturum olaylarının kaydı ve özetleri.</summary>
public interface IActivityService
{
    Task RecordVisitAsync(VisitRequest request, CancellationToken ct = default);
    Task RecordAsync(ActivityType type, string? email, string? name, string? clientIp, string? userAgent, CancellationToken ct = default);
    Task<ActivityStatsDto> GetStatsAsync(CancellationToken ct = default);
    Task<PagedResult<ActivityDto>> SearchAsync(ActivityType? type, int page, int pageSize, CancellationToken ct = default);
}

/// <summary>
/// Sistem sahibine (yöneticiye) anlık bildirim: yönetim paneli bildirimi + (ayarlıysa) Telegram ve e-posta.
/// Kuyruğa yazar; gönderim arka planda yapılır, isteği bekletmez.
/// </summary>
public interface IOwnerNotifier
{
    void Notify(NotificationType type, string title, string message);
}

/// <summary>Yardım asistanı (yapay zekâ). Anahtar tanımlıysa Claude, değilse yerleşik bilgi bankası yanıtlar.</summary>
public interface IAssistantService
{
    Task<AssistantReplyDto> ChatAsync(AssistantRequest request, CancellationToken ct = default);
}
