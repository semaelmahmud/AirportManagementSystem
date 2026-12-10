using AirportManagement.Core.DTOs;
using AirportManagement.Core.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace AirportManagement.Application.Common;

public static class QueryExtensions
{
    /// <summary>Sorguyu sayfalar: toplam kayıt sayısı + istenen sayfadaki kayıtlar.</summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var total = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return new PagedResult<T> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    /// <summary>Kayıt yoksa NotFoundException fırlatır (API'de HTTP 404'e dönüşür).</summary>
    public static async Task<T> FirstOrNotFoundAsync<T>(
        this IQueryable<T> query, string entityName, object key, CancellationToken ct)
        => await query.FirstOrDefaultAsync(ct) ?? throw new NotFoundException(entityName, key);
}
