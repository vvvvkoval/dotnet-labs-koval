
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Api.Dtos;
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
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ProductDto>>> GetAll()
    {
        var products = await _context.Products
            .Select(p => p.ToDto())
            .ToListAsync();

        return Ok(products);
    }

    // GET: api/products/5
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProductDto>> GetById(int id)
    {
        var product = await _context.Products
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product == null)
            return NotFound();

        return Ok(product.ToDto());
    }

    // GET: api/products/by-category/5
    [HttpGet("by-category/{categoryId:int}")]
    public async Task<ActionResult<IEnumerable<ProductDto>>> GetByCategory(
        int categoryId)
    {
        if (!await _context.Categories.AnyAsync(c => c.Id == categoryId))
            return NotFound("Категорію не знайдено.");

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
            return BadRequest("Вказано неіснуючу категорію.");
        }

        if (await _context.Products.AnyAsync(p => p.Sku == dto.Sku))
            return Conflict("Товар з таким SKU вже існує.");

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
            return NotFound();

        if (!await _context.Categories.AnyAsync(
            c => c.Id == dto.CategoryId))
        {
            return BadRequest("Вказано неіснуючу категорію.");
        }

        if (await _context.Products.AnyAsync(
            p => p.Sku == dto.Sku && p.Id != id))
        {
            return Conflict("Товар з таким SKU вже існує.");
        }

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
            return NotFound();

        if (await _context.OrderItems.AnyAsync(
            oi => oi.ProductId == id))
        {
            return Conflict(
                "Неможливо видалити товар, який є в замовленнях.");
        }

        _context.Products.Remove(product);
        await _context.SaveChangesAsync();

        return NoContent();
    }
}
