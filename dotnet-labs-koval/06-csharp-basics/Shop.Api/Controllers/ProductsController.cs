
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Api.Dtos;
using Shop.Api.Errors;
using Shop.Api.Extensions;
using Shop.DAL.Data;
using Shop.DAL.Entities;

namespace Shop.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly AppDbContext _context;

    public ProductsController(AppDbContext context)
    {
        _context = context;
    }

    // GET: api/products
    // Пагінація, пошук, фільтрація та сортування
    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductDto>>> GetAll(
        [FromQuery] PageQuery paging,
        [FromQuery] string? search,
        [FromQuery] int? categoryId,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection)
    {
        var query = _context.Products.AsQueryable();

        // Пошук за назвою
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(p => p.Name.Contains(search));
        }

        // Фільтрація за категорією
        if (categoryId.HasValue)
        {
            query = query.Where(
                p => p.CategoryId == categoryId.Value);
        }

        // Сортування
        query = (sortBy?.ToLower(), sortDirection?.ToLower()) switch
        {
            ("name", "desc") => query.OrderByDescending(p => p.Name),
            ("name", _) => query.OrderBy(p => p.Name),
            ("price", "desc") => query.OrderByDescending(p => p.Price),
            ("price", _) => query.OrderBy(p => p.Price),
            _ => query.OrderBy(p => p.Id)
        };

        // Загальна кількість товарів
        var totalCount = await query.CountAsync();

        // Отримання товарів поточної сторінки
        var products = await query
            .Select(p => p.ToDto())
            .ToPageAsync(paging.Page, paging.PageSize);

        var result = new PagedResult<ProductDto>(
            products,
            paging.Page,
            paging.PageSize,
            totalCount
        );

        return Ok(result);
    }

    // GET: api/products/5
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProductDto>> GetById(int id)
    {
        var product = await _context.Products
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product == null)
            throw new NotFoundException("Товар", id);

        return Ok(product.ToDto());
    }

    // GET: api/products/by-category/5
    [HttpGet("by-category/{categoryId:int}")]
    public async Task<ActionResult<IEnumerable<ProductDto>>> GetByCategory(
        int categoryId)
    {
        if (!await _context.Categories.AnyAsync(c => c.Id == categoryId))
            throw new NotFoundException("Категорію", categoryId);

        var products = await _context.Products
            .Where(p => p.CategoryId == categoryId)
            .Select(p => p.ToDto())
            .ToListAsync();

        return Ok(products);
    }

    // POST: api/products
    [HttpPost]
    public async Task<ActionResult<ProductDto>> Create(SaveProductDto dto)
    {
        if (!await _context.Categories.AnyAsync(
            c => c.Id == dto.CategoryId))
        {
            throw new NotFoundException("Категорію", dto.CategoryId);
        }

        if (await _context.Products.AnyAsync(p => p.Sku == dto.Sku))
            throw new ConflictException(
                "Товар з таким SKU вже існує.");

        if (dto.Price <= 0)
            throw new BusinessRuleException(
                "Ціна товару повинна бути більшою за нуль.");

        if (dto.Stock < 0)
            throw new BusinessRuleException(
                "Кількість товару не може бути від'ємною.");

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
        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetById),
            new { id = product.Id },
            product.ToDto());
    }

    // PUT: api/products/5
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id, SaveProductDto dto)
    {
        var product = await _context.Products.FindAsync(id);

        if (product == null)
            throw new NotFoundException("Товар", id);

        if (!await _context.Categories.AnyAsync(
            c => c.Id == dto.CategoryId))
        {
            throw new NotFoundException("Категорію", dto.CategoryId);
        }

        if (await _context.Products.AnyAsync(
            p => p.Sku == dto.Sku && p.Id != id))
        {
            throw new ConflictException(
                "Товар з таким SKU вже існує.");
        }

        if (dto.Price <= 0)
            throw new BusinessRuleException(
                "Ціна товару повинна бути більшою за нуль.");

        if (dto.Stock < 0)
            throw new BusinessRuleException(
                "Кількість товару не може бути від'ємною.");

        product.CategoryId = dto.CategoryId;
        product.Sku = dto.Sku;
        product.Name = dto.Name;
        product.Description = dto.Description;
        product.Price = dto.Price;
        product.Stock = dto.Stock;
        product.IsActive = dto.IsActive;

        await _context.SaveChangesAsync();

        return NoContent();
    }

    // DELETE: api/products/5
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var product = await _context.Products.FindAsync(id);

        if (product == null)
            throw new NotFoundException("Товар", id);

        if (await _context.OrderItems.AnyAsync(
            oi => oi.ProductId == id))
        {
            throw new ConflictException(
                "Неможливо видалити товар, який є в замовленнях.");
        }

        _context.Products.Remove(product);
        await _context.SaveChangesAsync();

        return NoContent();
    }
}
