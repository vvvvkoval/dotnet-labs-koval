
using Microsoft.EntityFrameworkCore;

namespace Shop.Api.Extensions;

public static class QueryableExtensions
{
    public static async Task<List<T>> ToPageAsync<T>(
        this IQueryable<T> query,
        int page,
        int pageSize)
    {
        return await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
    }
}
