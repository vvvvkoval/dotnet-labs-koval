
using Shop.DAL.Entities;

namespace Shop.Api.Dtos;

// DTO для категорій
public record CategoryDto(int Id, string Name, string? Description);

public record SaveCategoryDto(string Name, string? Description);

// DTO для товарів
public record ProductDto(
    int Id,
    int CategoryId,
    string Sku,
    string Name,
    string? Description,
    decimal Price,
    int Stock,
    bool IsActive
);

public record SaveProductDto(
    int CategoryId,
    string Sku,
    string Name,
    string? Description,
    decimal Price,
    int Stock,
    bool IsActive
);

// Перетворення Entity у DTO
public static class MappingExtensions
{
    public static CategoryDto ToDto(this Category category) =>
        new(category.Id, category.Name, category.Description);

    public static ProductDto ToDto(this Product product) =>
        new(
            product.Id,
            product.CategoryId,
            product.Sku,
            product.Name,
            product.Description,
            product.Price,
            product.Stock,
            product.IsActive
        );
}
