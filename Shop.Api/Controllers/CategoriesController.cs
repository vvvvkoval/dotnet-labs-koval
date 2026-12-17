using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Api.Auth;
using Shop.Api.Dtos;
using Shop.Api.Errors;
using Shop.DAL.Data;
using Shop.DAL.Entities;

namespace Shop.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = Policies.AdminOnly)]   // змінювати каталог може лише Admin
public class CategoriesController : ControllerBase
{
    private readonly AppDbContext _context;

    public CategoriesController(AppDbContext context)
    {
        _context = context;
    }

    // GET: api/categories
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<CategoryDto>>> GetAll(CancellationToken ct)
    {
        return await _context.Categories
            .OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Description))
            .ToListAsync(ct);
    }

    // GET: api/categories/5
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryDto>> GetById(int id, CancellationToken ct)
    {
        var category = await _context.Categories
            .Where(c => c.Id == id)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Description))
            .FirstOrDefaultAsync(ct);

        return category ?? throw new NotFoundException("Категорію", id);
    }

    // POST: api/categories
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryDto>> Create(
        SaveCategoryDto dto, CancellationToken ct)
    {
        if (await _context.Categories.AnyAsync(c => c.Name == dto.Name, ct))
            throw new ConflictException("Категорія з такою назвою вже існує.");

        var category = new Category
        {
            Name = dto.Name,
            Description = dto.Description
        };

        _context.Categories.Add(category);
        await _context.SaveChangesAsync(ct);

        return CreatedAtAction(
            nameof(GetById),
            new { id = category.Id },
            new CategoryDto(category.Id, category.Name, category.Description));
    }

    // PUT: api/categories/5
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        int id, SaveCategoryDto dto, CancellationToken ct)
    {
        var category = await _context.Categories.FindAsync([id], ct)
            ?? throw new NotFoundException("Категорію", id);

        if (await _context.Categories.AnyAsync(
            c => c.Name == dto.Name && c.Id != id, ct))
        {
            throw new ConflictException("Категорія з такою назвою вже існує.");
        }

        category.Name = dto.Name;
        category.Description = dto.Description;

        await _context.SaveChangesAsync(ct);

        return NoContent();
    }

    // DELETE: api/categories/5
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var category = await _context.Categories.FindAsync([id], ct)
            ?? throw new NotFoundException("Категорію", id);

        if (await _context.Products.AnyAsync(p => p.CategoryId == id, ct))
        {
            throw new ConflictException(
                "Неможливо видалити категорію, оскільки вона містить товари.");
        }

        _context.Categories.Remove(category);
        await _context.SaveChangesAsync(ct);

        return NoContent();
    }
}
