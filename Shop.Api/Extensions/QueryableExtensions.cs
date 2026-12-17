using Microsoft.EntityFrameworkCore;
using Shop.Api.Dtos;

namespace Shop.Api.Extensions;

public static class QueryableExtensions
{
    /// <summary>
    /// Запит, переданий сюди, уже відфільтрований і відсортований.
    /// Кількість рахується до Skip/Take.
    /// </summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, PageQuery page, CancellationToken ct)
    {
        var totalCount = await query.CountAsync(ct);

        var items = await query
            .Skip((page.Page - 1) * page.PageSize)
            .Take(page.PageSize)
            .ToListAsync(ct);

        return new PagedResult<T>(items, page.Page, page.PageSize, totalCount);
    }
}
