using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Api.Auth;
using Shop.Api.Dtos;
using Shop.Api.Errors;
using Shop.Api.Extensions;
using Shop.DAL.Data;
using Shop.DAL.Entities;

namespace Shop.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = Policies.AdminOnly)]   // змінювати каталог може лише Admin
public class ProductsController : ControllerBase
{
    private readonly AppDbContext _context;

    public ProductsController(AppDbContext context)
    {
        _context = context;
    }

    // GET: api/products?categoryId=1&search=ноут&sortBy=price&desc=true&page=1
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<ProductListItemDto>>> GetAll(
        [FromQuery] ProductQuery query, CancellationToken ct)
    {
        IQueryable<Product> products = _context.Products;

        if (query.CategoryId is not null)
        {
            products = products.Where(p => p.CategoryId == query.CategoryId);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim().ToLower();
            products = products.Where(p => p.Name.ToLower().Contains(search));
        }

        // ThenBy(Id) — стабільний порядок, щоб записи не перескакували між сторінками
        products = (query.SortBy?.ToLowerInvariant(), query.Desc) switch
        {
            ("name", false) => products.OrderBy(p => p.Name).ThenBy(p => p.Id),
            ("name", true) => products.OrderByDescending(p => p.Name).ThenBy(p => p.Id),
            ("price", false) => products.OrderBy(p => p.Price).ThenBy(p => p.Id),
            ("price", true) => products.OrderByDescending(p => p.Price).ThenBy(p => p.Id),
            (_, true) => products.OrderByDescending(p => p.Id),
            _ => products.OrderBy(p => p.Id),
        };

        return await products
            .Select(p => new ProductListItemDto(
                p.Id,
                p.CategoryId,
                p.Category.Name,
                p.Sku,
                p.Name,
                p.Price,
                p.Stock))
            .ToPagedResultAsync(query, ct);
    }

    // GET: api/products/5
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDetailsDto>> GetById(
        int id, CancellationToken ct)
    {
        return await LoadDetailsAsync(id, ct)
            ?? throw new NotFoundException("Товар", id);
    }

    // POST: api/products
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductDetailsDto>> Create(
        SaveProductDto dto, CancellationToken ct)
    {
        if (!await _context.Categories.AnyAsync(c => c.Id == dto.CategoryId, ct))
            throw new NotFoundException("Категорію", dto.CategoryId);

        if (await _context.Products.AnyAsync(p => p.Sku == dto.Sku, ct))
            throw new ConflictException("Товар з таким SKU вже існує.");

        var product = new Product
        {
            CategoryId = dto.CategoryId,
            Sku = dto.Sku,
            Name = dto.Name,
            Description = dto.Description,
            Price = dto.Price,
            Stock = dto.Stock,
            IsActive = dto.IsActive
        };

        _context.Products.Add(product);
        await _context.SaveChangesAsync(ct);

        return CreatedAtAction(
            nameof(GetById),
            new { id = product.Id },
            await LoadDetailsAsync(product.Id, ct));
    }

    // PUT: api/products/5
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        int id, SaveProductDto dto, CancellationToken ct)
    {
        var product = await _context.Products.FindAsync([id], ct)
            ?? throw new NotFoundException("Товар", id);

        if (!await _context.Categories.AnyAsync(c => c.Id == dto.CategoryId, ct))
            throw new NotFoundException("Категорію", dto.CategoryId);

        if (await _context.Products.AnyAsync(
            p => p.Sku == dto.Sku && p.Id != id, ct))
        {
            throw new ConflictException("Товар з таким SKU вже існує.");
        }

        product.CategoryId = dto.CategoryId;
        product.Sku = dto.Sku;
        product.Name = dto.Name;
        product.Description = dto.Description;
        product.Price = dto.Price;
        product.Stock = dto.Stock;
        product.IsActive = dto.IsActive;

        await _context.SaveChangesAsync(ct);

        return NoContent();
    }

    // DELETE: api/products/5
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var product = await _context.Products.FindAsync([id], ct)
            ?? throw new NotFoundException("Товар", id);

        if (await _context.OrderItems.AnyAsync(oi => oi.ProductId == id, ct))
        {
            throw new ConflictException(
                "Неможливо видалити товар, який є в замовленнях.");
        }

        _context.Products.Remove(product);
        await _context.SaveChangesAsync(ct);

        return NoContent();
    }

    private Task<ProductDetailsDto?> LoadDetailsAsync(int id, CancellationToken ct)
    {
        return _context.Products
            .Where(p => p.Id == id)
            .Select(p => new ProductDetailsDto(
                p.Id,
                p.CategoryId,
                p.Category.Name,
                p.Sku,
                p.Name,
                p.Description,
                p.Price,
                p.Stock,
                p.IsActive))
            .FirstOrDefaultAsync(ct);
    }
}
