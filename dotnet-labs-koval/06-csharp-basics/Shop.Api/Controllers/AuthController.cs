using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shop.Api.Auth;
using Shop.Api.Dtos;
using Shop.Api.Errors;
using Shop.DAL.Data;
using Shop.DAL.Entities;

namespace Shop.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IPasswordHasher<User> _hasher;
    private readonly TokenService _tokenService;
    private readonly JwtOptions _jwt;

    public AuthController(
        AppDbContext context,
        IPasswordHasher<User> hasher,
        TokenService tokenService,
        IOptions<JwtOptions> jwtOptions)
    {
        _context = context;
        _hasher = hasher;
        _tokenService = tokenService;
        _jwt = jwtOptions.Value;
    }

    // POST: api/auth/register
    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MeDto>> Register(
        RegisterDto dto, CancellationToken ct)
    {
        var email = dto.Email.Trim().ToLowerInvariant();

        if (await _context.Users.AnyAsync(u => u.Email == email, ct))
            throw new ConflictException("Користувач з такою поштою вже існує.");

        // Роль не приймається із запиту: інакше будь-хто зареєструється адміністратором
        var role = await _context.Roles
            .FirstAsync(r => r.Name == RoleNames.Customer, ct);

        var user = new User
        {
            Email = email,
            RoleId = role.Id,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _hasher.HashPassword(user, dto.Password);

        var customer = new Customer
        {
            User = user,   // користувач додається разом із профілем одним SaveChangesAsync
            FullName = dto.FullName.Trim(),
            Phone = dto.Phone,
            DeliveryAddress = dto.DeliveryAddress.Trim()
        };

        _context.Customers.Add(customer);
        await _context.SaveChangesAsync(ct);

        return Created("/api/me", new MeDto(
            user.Id, user.Email, role.Name, customer.Id, customer.FullName));
    }

    // POST: api/auth/login
    [HttpPost("login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenResponseDto>> Login(
        LoginDto dto, CancellationToken ct)
    {
        var email = dto.Email.Trim().ToLowerInvariant();

        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Email == email, ct);

        // Одне повідомлення на всі причини: не підказуємо, які email зареєстровано
        if (user == null || !user.IsActive ||
            _hasher.VerifyHashedPassword(user, user.PasswordHash, dto.Password)
                == PasswordVerificationResult.Failed)
        {
            return Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Не вдалося увійти",
                detail: "Неправильна електронна пошта або пароль.");
        }

        return Ok(await CreateTokens(user, user.Role.Name, ct));
    }

    // POST: api/auth/refresh
    [HttpPost("refresh")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenResponseDto>> Refresh(
        RefreshDto dto, CancellationToken ct)
    {
        var hash = HashToken(dto.RefreshToken);

        var stored = await _context.RefreshTokens
            .Include(t => t.User)
                .ThenInclude(u => u.Role)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (stored == null ||
            stored.RevokedAt != null ||
            stored.ExpiresAt <= DateTime.UtcNow ||
            !stored.User.IsActive)
        {
            return Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Не вдалося оновити токен",
                detail: "Refresh-токен недійсний або прострочений.");
        }

        stored.RevokedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(ct);

        return Ok(await CreateTokens(stored.User, stored.User.Role.Name, ct));
    }

    // POST: api/auth/logout
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Logout(RefreshDto dto, CancellationToken ct)
    {
        var hash = HashToken(dto.RefreshToken);

        var stored = await _context.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (stored != null && stored.RevokedAt == null)
        {
            stored.RevokedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(ct);
        }

        return NoContent();
    }

    private async Task<TokenResponseDto> CreateTokens(
        User user, string role, CancellationToken ct)
    {
        var (accessToken, expires) = _tokenService.CreateToken(user, role);

        var refreshToken = Convert.ToBase64String(
            RandomNumberGenerator.GetBytes(64));

        _context.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = HashToken(refreshToken),
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(_jwt.RefreshTokenDays)
        });

        await _context.SaveChangesAsync(ct);

        return new TokenResponseDto(accessToken, refreshToken, expires);
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }
}
