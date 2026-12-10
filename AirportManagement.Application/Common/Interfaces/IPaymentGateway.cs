using AirportManagement.Core.Enums;

namespace AirportManagement.Application.Common.Interfaces;

/// <summary>
/// Ödeme kuruluşu sözleşmesi. Uygulamanın geri kalanı hangi ödeme kuruluşunun
/// kullanıldığını BİLMEZ. Şu an tek uygulaması SimulatedPaymentGateway'dir
/// (gerçek para çekmez). Ürün gerçek bir müşteriye satıldığında, seçilen
/// ödeme kuruluşu için yeni bir sınıf yazılır ve DI kaydı değiştirilir;
/// başka hiçbir kod değişmez.
///
/// GÜVENLİK: Kart numarası bu sisteme HİÇ gelmez. Gerçek entegrasyonda kart
/// bilgisi ödeme kuruluşunun kendi güvenli formunda girilir (PCI DSS).
/// </summary>
public interface IPaymentGateway
{
    string ProviderName { get; }
    Task<PaymentGatewayResult> ChargeAsync(PaymentGatewayRequest request, CancellationToken ct = default);
    Task<PaymentGatewayResult> RefundAsync(string transactionReference, decimal amount, string currency, CancellationToken ct = default);
}

public record PaymentGatewayRequest(decimal Amount, string Currency, PaymentMethod Method, string OrderReference);

public record PaymentGatewayResult(bool Success, string TransactionReference, string? ErrorMessage = null);
