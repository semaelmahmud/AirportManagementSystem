using AirportManagement.Application.Common.Interfaces;
using AirportManagement.Core.Constants;
using AirportManagement.Core.Entities;
using AirportManagement.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace AirportManagement.Application.Common;

/// <summary>
/// Bildirim oluşturmayı tek yerde toplar. Bildirimler DbContext'e EKLENİR;
/// kaydetme (SaveChanges) işlemi çağıran servisin işlemiyle birlikte yapılır.
/// Böylece "uçuş iptal edildi ama bildirim gitmedi" gibi yarım işlem olmaz.
/// </summary>
public static class NotificationFactory
{
    /// <summary>Bir uçuştaki, kullanıcı hesabı olan tüm yolculara bildirim ekler.</summary>
    public static async Task AddForFlightPassengersAsync(
        IApplicationDbContext db, int flightId, NotificationType type, string title, string message, CancellationToken ct)
    {
        var userIds = await db.Tickets
            .Where(t => t.FlightId == flightId
                        && t.Status != TicketStatus.Cancelled && t.Status != TicketStatus.Refunded
                        && t.Passenger.UserId != null)
            .Select(t => t.Passenger.UserId!.Value)
            .Distinct()
            .ToListAsync(ct);

        foreach (var userId in userIds)
            db.Notifications.Add(Create(type, title, message, userId: userId, flightId: flightId));
    }

    public static void AddForRole(IApplicationDbContext db, string role, NotificationType type, string title, string message, int? flightId = null)
        => db.Notifications.Add(Create(type, title, message, role: role, flightId: flightId));

    public static void AddForUser(IApplicationDbContext db, int? userId, NotificationType type, string title, string message, int? flightId = null)
    {
        if (userId is null) return;
        db.Notifications.Add(Create(type, title, message, userId: userId, flightId: flightId));
    }

    /// <summary>Operasyon yöneticilerine (Administrator + AirportManager) bildirim.</summary>
    public static void AddForManagers(IApplicationDbContext db, NotificationType type, string title, string message, int? flightId = null)
    {
        AddForRole(db, Roles.AirportManager, type, title, message, flightId);
        AddForRole(db, Roles.Administrator, type, title, message, flightId);
    }

    private static Notification Create(NotificationType type, string title, string message,
        int? userId = null, string? role = null, int? flightId = null) => new()
    {
        Type = type,
        Title = title,
        Message = message,
        UserId = userId,
        TargetRole = role,
        FlightId = flightId
    };
}
