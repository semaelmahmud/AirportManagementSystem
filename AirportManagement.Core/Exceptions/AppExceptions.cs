namespace AirportManagement.Core.Exceptions;

// =====================================================================
// UYGULAMA HATALARI
// Servisler bu hataları fırlatır; API'deki ExceptionHandlingMiddleware
// bunları uygun HTTP durum koduna çevirir (404, 409, 422, 403).
// Böylece her controller'da try/catch yazmak gerekmez.
// =====================================================================

/// <summary>Kayıt bulunamadı → HTTP 404</summary>
public class NotFoundException(string entityName, object key)
    : Exception($"{entityName} bulunamadı (anahtar: {key}).");

/// <summary>Benzersizlik çakışması (örn. aynı koltuk, aynı e-posta) → HTTP 409</summary>
public class ConflictException(string message) : Exception(message);

/// <summary>İş kuralı ihlali (örn. iptal edilmiş uçuşa check-in) → HTTP 422</summary>
public class BusinessRuleException(string message) : Exception(message);

/// <summary>Yetkisiz işlem (örn. başkasının rezervasyonunu görme) → HTTP 403</summary>
public class ForbiddenAccessException(string message = "Bu işlem için yetkiniz yok.") : Exception(message);
