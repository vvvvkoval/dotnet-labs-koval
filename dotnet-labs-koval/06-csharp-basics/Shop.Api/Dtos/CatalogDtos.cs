using System.ComponentModel.DataAnnotations;

namespace Shop.Api.Dtos;

// ---- Категорії ----
public record CategoryDto(int Id, string Name, string? Description);

public record SaveCategoryDto(
    [StringLength(100, MinimumLength = 2)] string Name,
    [StringLength(500)] string? Description);

// ---- Товари ----
public record ProductListItemDto(
    int Id,
    int CategoryId,
    string CategoryName,
    string Sku,
    string Name,
    decimal Price,
    int Stock);

public record ProductDetailsDto(
    int Id,
    int CategoryId,
    string CategoryName,
    string Sku,
    string Name,
    string? Description,
    decimal Price,
    int Stock,
    bool IsActive);

public record SaveProductDto(
    [Range(1, int.MaxValue)] int CategoryId,
    [RegularExpression(@"^[A-Z0-9-]{3,20}$", ErrorMessage = "Артикул: 3–20 символів, великі латинські літери, цифри й дефіс")] string Sku,
    [StringLength(100, MinimumLength = 2)] string Name,
    [StringLength(1000)] string? Description,
    [Range(0.01, 1_000_000)] decimal Price,
    [Range(0, int.MaxValue)] int Stock,
    bool IsActive);

public class ProductQuery : PageQuery
{
    public int? CategoryId { get; set; }

    [StringLength(100)]
    public string? Search { get; set; }

    [RegularExpression("(?i)^(name|price)$", ErrorMessage = "sortBy: name або price")]
    public string? SortBy { get; set; }

    public bool Desc { get; set; }
}
