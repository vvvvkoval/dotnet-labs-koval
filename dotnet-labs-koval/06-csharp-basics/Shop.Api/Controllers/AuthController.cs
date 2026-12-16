
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Shop.Api.Dtos;
using Shop.Api.Errors;
using Shop.DAL.Data;
using Shop.DAL.Entities;
using Shop.Api.Auth;
namespace Shop.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly PasswordHasher<User> _hasher = new();
    private readonly TokenService _tokenService;

    public AuthController(
    AppDbContext context,
    IConfiguration configuration,
    TokenService tokenService)
{
    _context = context;
    _configuration = configuration;
    _tokenService = tokenService;
}

    [HttpPost("register")]
    public async Task<ActionResult<TokenResponseDto>> Register(
        RegisterDto dto)
    {
        var email = dto.Email.Trim().ToLowerInvariant();

        if (await _context.Users.AnyAsync(u => u.Email == email))
            throw new ConflictException("Користувач з такою поштою вже існує.");

        var role = await _context.Roles
            .FirstOrDefaultAsync(r => r.Name == "Customer");

        if (role == null)
        {
            role = new Role { Name = "Customer" };
            _context.Roles.Add(role);
            await _context.SaveChangesAsync();
        }

        var user = new User
        {
            Email = email,
            RoleId = role.Id,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        user.PasswordHash = _hasher.HashPassword(user, dto.Password);

        _context.Users.Add(user);

        _context.Customers.Add(new Customer
        {
            User = user,
            FullName = dto.FullName,
            Phone = dto.Phone,
            DeliveryAddress = dto.DeliveryAddress
        });

        await _context.SaveChangesAsync();

        return Ok(await CreateTokens(user, role.Name));
    }

    [HttpPost("login")]
    public async Task<ActionResult<TokenResponseDto>> Login(
        LoginDto dto)
    {
        var email = dto.Email.Trim().ToLowerInvariant();

        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Email == email);

        if (user == null || !user.IsActive ||
            _hasher.VerifyHashedPassword(
                user, user.PasswordHash, dto.Password)
                == PasswordVerificationResult.Failed)
        {
           return Unauthorized(new ProblemDetails
{
    Status = StatusCodes.Status401Unauthorized,
    Title = "Не вдалося увійти",
    Detail = "Неправильна електронна пошта або пароль."
});
        }

        return Ok(await CreateTokens(user, user.Role.Name));
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<TokenResponseDto>> Refresh(
        RefreshDto dto)
    {
        var hash = HashToken(dto.RefreshToken);

        var stored = await _context.RefreshTokens
            .Include(t => t.User)
                .ThenInclude(u => u.Role)
            .FirstOrDefaultAsync(t => t.TokenHash == hash);

        if (stored == null ||
            stored.RevokedAt != null ||
            stored.ExpiresAt <= DateTime.UtcNow ||
            !stored.User.IsActive)
        {
            throw new BusinessRuleException(
                "Refresh-токен недійсний або прострочений.");
        }

        stored.RevokedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        return Ok(await CreateTokens(stored.User, stored.User.Role.Name));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(RefreshDto dto)
    {
        var hash = HashToken(dto.RefreshToken);

        var stored = await _context.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == hash);

        if (stored != null && stored.RevokedAt == null)
        {
            stored.RevokedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }

        return NoContent();
    }

    [Authorize]
    [HttpGet("/api/me")]
    public async Task<ActionResult<UserProfileDto>> Me()
    {
        var userId = int.Parse(
            User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null)
            throw new NotFoundException("Користувача", userId);

        return Ok(new UserProfileDto(
            user.Id, user.Email, user.Role.Name, user.IsActive));
    }

    private async Task<TokenResponseDto> CreateTokens(
    User user, string role)
{
    var (accessToken, expires) =
        _tokenService.CreateToken(user, role);

    var section = _configuration.GetSection("Jwt");

    var refreshToken = Convert.ToBase64String(
        RandomNumberGenerator.GetBytes(64));

    var refreshDays = double.Parse(
        section["RefreshTokenDays"]!);

    _context.RefreshTokens.Add(new RefreshToken
    {
        UserId = user.Id,
        TokenHash = HashToken(refreshToken),
        CreatedAt = DateTime.UtcNow,
        ExpiresAt = DateTime.UtcNow.AddDays(refreshDays)
    });

    await _context.SaveChangesAsync();

    return new TokenResponseDto(
        accessToken, refreshToken, expires);
}
    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }
}
