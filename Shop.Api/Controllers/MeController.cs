using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Api.Auth;
using Shop.Api.Dtos;
using Shop.Api.Errors;
using Shop.DAL.Data;

namespace Shop.Api.Controllers;

[ApiController]
[Route("api/me")]
[Authorize]
public class MeController : ControllerBase
{
    private readonly AppDbContext _context;

    public MeController(AppDbContext context)
    {
        _context = context;
    }

    // GET: api/me
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MeDto>> Get(CancellationToken ct)
    {
        var userId = User.GetUserId();

        // Користувача могли видалити, поки токен ще діє
        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("Користувача", userId);

        var customer = await _context.Customers
            .FirstOrDefaultAsync(c => c.UserId == userId, ct);

        return new MeDto(
            user.Id, user.Email, user.Role.Name,
            customer?.Id, customer?.FullName);
    }
}
