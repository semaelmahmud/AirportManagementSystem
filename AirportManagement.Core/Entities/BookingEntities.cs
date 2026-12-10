using AirportManagement.Core.Entities.Common;
using AirportManagement.Core.Enums;

namespace AirportManagement.Core.Entities;

// =====================================================================
// REZERVASYON ZİNCİRİ
//   Reservation (1 PNR)  ──<  Ticket (her yolcu için 1 bilet, 1 koltuk)
//         │                       │
//         └──<  Payment           └── CheckIn (0..1) ── Biniş kartı
// =====================================================================

/// <summary>Rezervasyon. Bir PNR kodu altında bir veya daha fazla bilet bulunur.</summary>
public class Reservation : BaseEntity
{
    /// <summary>6 karakterlik rezervasyon kodu (örn. K7QX2M). Benzersiz.</summary>
    public string PnrCode { get; set; } = string.Empty;

    /// <summary>Rezervasyonu yapan (iletişim kurulacak) yolcu.</summary>
    public int PassengerId { get; set; }
    public Passenger Passenger { get; set; } = null!;

    public int FlightId { get; set; }
    public Flight Flight { get; set; } = null!;

    public DateTime ReservationDate { get; set; }
    public ReservationStatus Status { get; set; } = ReservationStatus.Pending;
    public decimal TotalAmount { get; set; }
    public string? Notes { get; set; }

    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}

/// <summary>
/// Bilet. Aynı uçuşta aynı koltuk iki kez satılamaz:
/// (FlightId, SeatNumber) için veritabanında FİLTRELİ BENZERSİZ İNDEKS vardır
/// (iptal/iade edilmiş biletler hariç).
/// </summary>
public class Ticket : BaseEntity
{
    /// <summary>13 haneli bilet numarası. Benzersiz.</summary>
    public string TicketNumber { get; set; } = string.Empty;

    public int ReservationId { get; set; }
    public Reservation Reservation { get; set; } = null!;

    public int PassengerId { get; set; }
    public Passenger Passenger { get; set; } = null!;

    public int FlightId { get; set; }
    public Flight Flight { get; set; } = null!;

    /// <summary>Koltuk (örn. 12A). Rezervasyonda seçilmezse check-in sırasında atanır.</summary>
    public string? SeatNumber { get; set; }
    public SeatClass SeatClass { get; set; } = SeatClass.Economy;
    public decimal Price { get; set; }
    public TicketStatus Status { get; set; } = TicketStatus.Reserved;

    public CheckIn? CheckIn { get; set; }
}

public class CheckIn : BaseEntity
{
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;

    public DateTime CheckInTime { get; set; }
    public string SeatNumber { get; set; } = string.Empty;

    /// <summary>Biniş kartı numarası. Benzersiz.</summary>
    public string BoardingPassNumber { get; set; } = string.Empty;
    public int BoardingGroup { get; set; }
    public DateTime BoardingTime { get; set; }

    /// <summary>Biniş kartındaki QR kodun içeriği (bilet + uçuş + koltuk bilgisi).</summary>
    public string QrCodeData { get; set; } = string.Empty;

    public bool IsOnline { get; set; }

    /// <summary>Gişede yapıldıysa işlemi yapan personel.</summary>
    public int? EmployeeId { get; set; }
    public Employee? Employee { get; set; }
}

/// <summary>Ödeme. GERÇEK ÖDEME ENTEGRASYONU YOKTUR — sistem ödemeyi simüle eder ve kart bilgisi saklamaz.</summary>
public class Payment : BaseEntity
{
    public int ReservationId { get; set; }
    public Reservation Reservation { get; set; } = null!;

    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

    /// <summary>Simülasyon işlem referansı (örn. SIM-20261205-8F3K2Q). Benzersiz.</summary>
    public string TransactionReference { get; set; } = string.Empty;
    public DateTime? PaidAt { get; set; }

    // İade bilgileri
    public decimal RefundedAmount { get; set; }
    public DateTime? RefundedAt { get; set; }
    public string? RefundReason { get; set; }
}
