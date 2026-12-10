using AirportManagement.Core.Entities.Common;

namespace AirportManagement.Core.Entities;

/// <summary>
/// Döviz kuru. Kaynak: TCMB "gösterge niteliğindeki" günlük kurlar (https://www.tcmb.gov.tr/kurlar/today.xml).
/// Sistemdeki tüm fiyatlar TRY olarak saklanır; diğer para birimleri bu tablo ile gösterim anında çevrilir.
/// Bir kur günü (RateDate) için her para biriminden tek kayıt olur.
/// </summary>
public class ExchangeRate : BaseEntity
{
    /// <summary>ISO 4217 kodu (USD, EUR, GBP…).</summary>
    public string CurrencyCode { get; set; } = string.Empty;
    public string CurrencyName { get; set; } = string.Empty;
    /// <summary>Kurun kaç birim için verildiği (JPY için 100).</summary>
    public int Unit { get; set; } = 1;
    public decimal ForexBuying { get; set; }
    public decimal ForexSelling { get; set; }
    /// <summary>TCMB bülten tarihi.</summary>
    public DateOnly RateDate { get; set; }
    public string Source { get; set; } = "TCMB";
}
