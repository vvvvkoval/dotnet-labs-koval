namespace Shop.Api.Dtos;

public record CustomerListDto(
    int Id,
    string FullName,
    string Phone,
    string DeliveryAddress,
    string? Email,
    int OrdersCount);
