using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Threading.Channels;
using AirportManagement.Core.Constants;
using AirportManagement.Core.Entities;
using AirportManagement.Core.Enums;
using AirportManagement.Core.Interfaces.Services;
using AirportManagement.Infrastructure.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AirportManagement.Infrastructure.Services;

/// <summary>
/// SİSTEM SAHİBİNE BİLDİRİM
/// Ziyaret, giriş, hatalı giriş, yeni kayıt, öneri/şikayet ve değerlendirme olaylarında yöneticiye haber verir:
///  1) Yönetim paneli bildirimi (Notifications tablosu, rol: Administrator) — her zaman
///  2) Telegram mesajı — appsettings: OwnerNotifications:Telegram:BotToken + ChatId doluysa
///  3) E-posta — appsettings: OwnerNotifications:Email:Smtp* + To doluysa
/// Bildirimler bir kuyruğa yazılır ve arka planda gönderilir; kullanıcının isteği beklemez.
/// </summary>
public class OwnerNotifier : IOwnerNotifier
{
    private readonly Channel<(NotificationType Type, string Title, string Message)> _queue =
        Channel.CreateBounded<(NotificationType, string, string)>(new BoundedChannelOptions(500) { FullMode = BoundedChannelFullMode.DropOldest });

    public ChannelReader<(NotificationType Type, string Title, string Message)> Reader => _queue.Reader;

    public void Notify(NotificationType type, string title, string message) => _queue.Writer.TryWrite((type, title, message));
}

public class OwnerNotificationSender(
    OwnerNotifier notifier,
    IServiceScopeFactory scopes,
    IHttpClientFactory httpFactory,
    IConfiguration configuration,
    ILogger<OwnerNotificationSender> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var (type, title, message) in notifier.Reader.ReadAllAsync(stoppingToken))
        {
            try { await SaveAsync(type, title, message, stoppingToken); }
            catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogWarning(ex, "Panel bildirimi kaydedilemedi."); }
            try { await TelegramAsync(type, title, message, stoppingToken); }
            catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogWarning("Telegram bildirimi gönderilemedi: {Message}", ex.Message); }
            try { await EmailAsync(title, message, stoppingToken); }
            catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogWarning("E-posta bildirimi gönderilemedi: {Message}", ex.Message); }
        }
    }

    private async Task SaveAsync(NotificationType type, string title, string message, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AirportDbContext>();
        db.Notifications.Add(new Notification { TargetRole = Roles.Administrator, Type = type, Title = Cut(title, 150), Message = Cut(message, 500) });
        await db.SaveChangesAsync(ct);
    }

    private async Task TelegramAsync(NotificationType type, string title, string message, CancellationToken ct)
    {
        var token = configuration["OwnerNotifications:Telegram:BotToken"];
        var chat = configuration["OwnerNotifications:Telegram:ChatId"];
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(chat)) return;
        // Hangi olaylar Telegram'a gitsin? Varsayılan: hepsi. "Visit" çok sık olabileceği için kapatılabilir.
        if (type == NotificationType.Activity && title.StartsWith("Siteye") && !configuration.GetValue("OwnerNotifications:Telegram:SendVisits", true)) return;
        var icon = type switch
        {
            NotificationType.Security => "🔐", NotificationType.Feedback => "📨", NotificationType.Review => "⭐", NotificationType.Activity => "👤", _ => "✈️"
        };
        var client = httpFactory.CreateClient("telegram");
        using var res = await client.PostAsJsonAsync($"https://api.telegram.org/bot{token}/sendMessage",
            new { chat_id = chat, text = $"{icon} {title}\n{message}", disable_web_page_preview = true }, ct);
        if (!res.IsSuccessStatusCode) logger.LogWarning("Telegram yanıtı: {Status}", res.StatusCode);
    }

    private async Task EmailAsync(string title, string message, CancellationToken ct)
    {
        var host = configuration["OwnerNotifications:Email:SmtpHost"];
        var to = configuration["OwnerNotifications:Email:To"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(to)) return;
        using var smtp = new SmtpClient(host, configuration.GetValue("OwnerNotifications:Email:SmtpPort", 587))
        {
            EnableSsl = configuration.GetValue("OwnerNotifications:Email:EnableSsl", true),
            Credentials = new NetworkCredential(configuration["OwnerNotifications:Email:User"], configuration["OwnerNotifications:Email:Password"])
        };
        var from = configuration["OwnerNotifications:Email:From"] ?? configuration["OwnerNotifications:Email:User"] ?? to;
        using var mail = new MailMessage(from, to, $"[Airport Management] {title}", message);
        await smtp.SendMailAsync(mail, ct);
    }

    private static string Cut(string s, int n) => s.Length <= n ? s : s[..n];
}
