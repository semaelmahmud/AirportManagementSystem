namespace AirportManagement.Core.Constants;

/// <summary>
/// Sistemdeki kullanıcı rolleri.
/// Rol adlarını kodun her yerinde "Administrator" gibi metin olarak yazmak yerine
/// bu sabitleri kullanırız. Böylece yazım hatası derleme anında yakalanır.
/// </summary>
public static class Roles
{
    public const string Administrator = "Administrator";
    public const string AirportManager = "AirportManager";
    public const string Passenger = "Passenger";
    public const string CheckInOfficer = "CheckInOfficer";
    public const string BaggageOfficer = "BaggageOfficer";
    public const string SecurityOfficer = "SecurityOfficer";
    public const string HRManager = "HRManager";
    public const string FinanceOfficer = "FinanceOfficer";

    /// <summary>Tüm roller - veritabanına başlangıç verisi (seed) eklerken kullanılacak.</summary>
    public static readonly IReadOnlyList<string> All =
    [
        Administrator, AirportManager, Passenger, CheckInOfficer,
        BaggageOfficer, SecurityOfficer, HRManager, FinanceOfficer
    ];
}
