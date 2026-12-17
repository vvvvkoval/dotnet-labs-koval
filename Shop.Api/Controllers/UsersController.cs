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
[Authorize(Policy = Policies.AdminOnly)]
public class UsersController : ControllerBase
{
    private readonly AppDbContext _context;

    public UsersController(AppDbContext context)
    {
        _context = context;
    }

    // GET: api/users?page=1&pageSize=10
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<UserListItemDto>>> GetAll(
        [FromQuery] PageQuery paging, CancellationToken ct)
    {
        return await _context.Users
            .OrderBy(u => u.Id)
            .Select(u => new UserListItemDto(
                u.Id,
                u.Email,
                u.Role.Name,
                u.IsActive,
                u.CreatedAt))
            .ToPagedResultAsync(paging, ct);
    }

    // PUT: api/users/5/role
    [HttpPut("{id:int}/role")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeRole(
        int id, ChangeUserRoleDto dto, CancellationToken ct)
    {
        var user = await _context.Users.FindAsync([id], ct)
            ?? throw new NotFoundException("Користувача", id);

        // Інакше в системі може не лишитися жодного адміністратора
        if (id == User.GetUserId() && dto.Role != RoleNames.Admin)
            throw new ConflictException("Не можна зняти роль Admin із себе.");

        var role = await _context.Roles
            .FirstOrDefaultAsync(r => r.Name == dto.Role, ct)
            ?? throw new NotFoundException("Роль", dto.Role);

        user.RoleId = role.Id;
        await _context.SaveChangesAsync(ct);

        // Нова роль діятиме з наступним входом користувача
        return NoContent();
    }
}
