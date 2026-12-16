
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Api.Dtos;
using Shop.Api.Errors;
using Shop.Api.Extensions;
using Shop.DAL.Data;

namespace Shop.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "AdminOnly")]
public class UsersController : ControllerBase
{
    private readonly AppDbContext _context;

    public UsersController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<UserListItemDto>>> GetAll(
        [FromQuery] PageQuery paging)
    {
        var query = _context.Users
            .OrderBy(u => u.Id)
            .Select(u => new UserListItemDto(
                u.Id,
                u.Email,
                u.Role.Name,
                u.IsActive,
                u.CreatedAt));

        var totalCount = await query.CountAsync();
        var items = await query.ToPageAsync(
            paging.Page, paging.PageSize);

        return Ok(new PagedResult<UserListItemDto>(
            items,
            paging.Page,
            paging.PageSize,
            totalCount));
    }

    [HttpPut("{id:int}/role")]
    public async Task<IActionResult> ChangeRole(
        int id,
        [FromBody] ChangeUserRoleDto dto)
    {
        var user = await _context.Users.FindAsync(id);

        if (user == null)
            throw new NotFoundException("Користувача", id);

        var currentUserId = int.Parse(
            User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        if (id == currentUserId && dto.Role != "Admin")
            throw new ConflictException(
                "Не можна зняти роль Admin із себе.");

        var role = await _context.Roles
            .FirstOrDefaultAsync(r => r.Name == dto.Role);

        if (role == null)
            throw new NotFoundException("Роль", dto.Role);

        user.RoleId = role.Id;

        await _context.SaveChangesAsync();

        return NoContent();
    }
}

public record UserListItemDto(
    int Id,
    string Email,
    string Role,
    bool IsActive,
    DateTime CreatedAt);

public record ChangeUserRoleDto(
    [Required]
    [RegularExpression("^(Admin|Staff|Customer)$")]
    string Role);
