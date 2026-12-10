namespace AirportManagement.Core.Entities.Common;

/// <summary>
/// Tüm tabloların ortak alanları.
/// - Id: Birincil anahtar (Primary Key)
/// - CreatedAt / UpdatedAt: Kayıt ne zaman oluşturuldu / güncellendi (DbContext otomatik doldurur)
/// - IsDeleted / DeletedAt: "Soft delete" — kayıt fiziksel olarak SİLİNMEZ, sadece silinmiş olarak işaretlenir.
///   Böylece geçmiş rezervasyonlar, ödemeler ve raporlar bozulmaz.
/// </summary>
public abstract class BaseEntity
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
}
