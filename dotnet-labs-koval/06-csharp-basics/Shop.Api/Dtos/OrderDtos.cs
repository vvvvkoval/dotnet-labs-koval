
using Shop.DAL.Entities;

namespace Shop.Api.Dtos;

public record CreateOrderDto(
    int? CustomerId,
    List<CreateOrderItemDto> Items);

public record CreateOrderItemDto(
    int ProductId,
    int Quantity);

public record UpdateOrderItemDto(
    int Quantity);

public record UpdateOrderStatusDto(
    OrderStatus Status);

public record OrderItemDto(
    int Id,
    int ProductId,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal Total);

public record OrderListDto(
    int Id,
    int CustomerId,
    string CustomerName,
    DateTime CreatedAt,
    OrderStatus Status);

public record OrderDetailsDto(
    int Id,
    int CustomerId,
    string CustomerName,
    string Phone,
    string DeliveryAddress,
    DateTime CreatedAt,
    OrderStatus Status,
    List<OrderItemDto> Items,
    decimal Total);
