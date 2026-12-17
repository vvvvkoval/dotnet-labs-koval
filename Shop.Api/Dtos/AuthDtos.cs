using System.ComponentModel.DataAnnotations;

namespace Shop.Api.Dtos;

public record RegisterDto(
    [EmailAddress, StringLength(100)] string Email,
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Пароль має містити щонайменше 8 символів")] string Password,
    [StringLength(100, MinimumLength = 2)] string FullName,
    [RegularExpression(@"^\+380\d{9}$", ErrorMessage = "Телефон у форматі +380XXXXXXXXX")] string Phone,
    [StringLength(200, MinimumLength = 5)] string DeliveryAddress);

public record LoginDto(
    [EmailAddress] string Email,
    string Password);

public record RefreshDto(string RefreshToken);

public record TokenResponseDto(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt);

/// <summary>CustomerId і FullName — null для Staff і Admin: профілю клієнта в них немає.</summary>
public record MeDto(
    int UserId,
    string Email,
    string Role,
    int? CustomerId,
    string? FullName);
