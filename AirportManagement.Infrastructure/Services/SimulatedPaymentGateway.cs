using AirportManagement.Application.Common;
using AirportManagement.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;

namespace AirportManagement.Infrastructure.Services;

/// <summary>
/// SİMÜLASYON ödeme sağlayıcısı: gerçek para çekmez, gerçek bir kuruluşa bağlanmaz.
/// Her işlemi onaylar ve "SIM-" ile başlayan bir işlem referansı üretir.
/// Gerçek bir ödeme kuruluşuyla çalışmak için IPaymentGateway'i uygulayan yeni bir
/// sınıf yazılır ve Infrastructure/DependencyInjection.cs içindeki kayıt değiştirilir.
/// </summary>
public class SimulatedPaymentGateway(ILogger<SimulatedPaymentGateway> logger) : IPaymentGateway
{
    public string ProviderName => "Simulation";

    public Task<PaymentGatewayResult> ChargeAsync(PaymentGatewayRequest request, CancellationToken ct = default)
    {
        var reference = CodeGenerator.TransactionReference(DateTime.Now);
        // Not: Loga yalnızca sipariş referansı ve tutar yazılır; kişisel veri yazılmaz.
        logger.LogInformation("Simülasyon ödeme onaylandı: {Order} {Amount} {Currency} → {Reference}",
            request.OrderReference, request.Amount, request.Currency, reference);
        return Task.FromResult(new PaymentGatewayResult(true, reference));
    }

    public Task<PaymentGatewayResult> RefundAsync(string transactionReference, decimal amount, string currency, CancellationToken ct = default)
    {
        logger.LogInformation("Simülasyon iade onaylandı: {Reference} {Amount} {Currency}", transactionReference, amount, currency);
        return Task.FromResult(new PaymentGatewayResult(true, transactionReference));
    }
}
