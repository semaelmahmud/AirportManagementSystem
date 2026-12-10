namespace AirportManagement.Core.DTOs;

// =====================================================================
// DTO (Data Transfer Object) NEDİR?
// Veritabanı entity'lerini doğrudan dışarı açmayız. API'ye gelen ve
// API'den dönen veriler için ayrı, sade sınıflar kullanırız:
//  - Hassas/iç alanlar (IsDeleted, UserId...) dışarı sızmaz
//  - Web ve WPF aynı DTO'ları kullanır (Core projesi ortak)
// İstek (request) DTO'ları "class" (değiştirilebilir, form bağlamaya uygun),
// yanıt (response) DTO'ları "record" (salt okunur) olarak tanımlanmıştır.
// =====================================================================

/// <summary>Sayfalanmış liste sonucu.</summary>
public record PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int TotalCount { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

/// <summary>Tüm API hatalarının ortak biçimi (ProblemDetails benzeri).</summary>
public record ApiErrorResponse
{
    public int Status { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? Detail { get; init; }
    public IDictionary<string, string[]>? Errors { get; init; }
    public string? TraceId { get; init; }
}

/// <summary>Açılır listeler (ComboBox / SelectBox) için basit Id + ad çifti.</summary>
public record LookupItemDto(int Id, string Name);

/// <summary>Grafikler için etiket + değer.</summary>
public record ChartPointDto(string Label, decimal Value);
