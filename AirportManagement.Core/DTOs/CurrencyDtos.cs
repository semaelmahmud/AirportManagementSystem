namespace AirportManagement.Core.DTOs;

/// <summary>Bir para biriminin TRY karşılığı. RateToTry = 1 birim dövizin kaç TL olduğu.</summary>
public record CurrencyRateDto
{
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public int Unit { get; init; } = 1;
    public decimal ForexBuying { get; init; }
    public decimal ForexSelling { get; init; }
    public decimal RateToTry { get; init; }
    public DateOnly RateDate { get; init; }
    public string Source { get; init; } = string.Empty;
}

public record CurrencyRatesDto
{
    public string BaseCurrency { get; init; } = "TRY";
    public DateOnly RateDate { get; init; }
    public string Source { get; init; } = string.Empty;
    public IReadOnlyList<CurrencyRateDto> Rates { get; init; } = [];
}

public record CurrencyConversionDto
{
    public decimal Amount { get; init; }
    public string From { get; init; } = string.Empty;
    public string To { get; init; } = string.Empty;
    public decimal Result { get; init; }
    /// <summary>1 From = Rate To</summary>
    public decimal Rate { get; init; }
    public DateOnly RateDate { get; init; }
}
