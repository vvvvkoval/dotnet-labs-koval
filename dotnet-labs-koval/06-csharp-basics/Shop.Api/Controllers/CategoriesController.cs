
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Api.Dtos;
using Shop.Api.Errors;
using Shop.DAL.Data;
using Shop.DAL.Entities;

namespace Shop.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CategoriesController : ControllerBase
{
    private readonly AppDbContext _context;

    public CategoriesController(AppDbContext context)
    {
        _context = context;
    }

    // GET: api/categories
    [HttpGet]
    public async Task<ActionResult<IEnumerable<CategoryDto>>> GetAll()
    {
        var categories = await _context.Categories
            .Select(c => c.ToDto())
            .ToListAsync();

        return Ok(categories);
    }

    // GET: api/categories/5
    [HttpGet("{id:int}")]
    public async Task<ActionResult<CategoryDto>> GetById(int id)
    {
        var category = await _context.Categories
            .FirstOrDefaultAsync(c => c.Id == id);

        if (category == null)
            throw new NotFoundException("Категорію", id);

        return Ok(category.ToDto());
    }

    // POST: api/categories
    [HttpPost]
    public async Task<ActionResult<CategoryDto>> Create(
        SaveCategoryDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new BusinessRuleException(
                "Назва категорії не може бути порожньою.");

        if (await _context.Categories.AnyAsync(
            c => c.Name == dto.Name))
        {
            throw new ConflictException(
                "Категорія з такою назвою вже існує.");
        }

        var category = new Category
        {
            Name = dto.Name,
            Description = dto.Description
        };

        _context.Categories.Add(category);
        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetById),
            new { id = category.Id },
            category.ToDto());
    }

    // PUT: api/categories/5
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id, SaveCategoryDto dto)
    {
        var category = await _context.Categories
            .FindAsync(id);

        if (category == null)
            throw new NotFoundException("Категорію", id);

        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new BusinessRuleException(
                "Назва категорії не може бути порожньою.");

        if (await _context.Categories.AnyAsync(
            c => c.Name == dto.Name && c.Id != id))
        {
            throw new ConflictException(
                "Категорія з такою назвою вже існує.");
        }

        category.Name = dto.Name;
        category.Description = dto.Description;

        await _context.SaveChangesAsync();

        return NoContent();
    }

    // DELETE: api/categories/5
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var category = await _context.Categories
            .FindAsync(id);

        if (category == null)
            throw new NotFoundException("Категорію", id);

        if (await _context.Products.AnyAsync(
            p => p.CategoryId == id))
        {
            throw new ConflictException(
                "Неможливо видалити категорію, оскільки вона містить товари.");
        }

        _context.Categories.Remove(category);
        await _context.SaveChangesAsync();

        return NoContent();
    }
}
