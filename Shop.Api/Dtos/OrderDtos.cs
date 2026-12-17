using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Shop.DAL.Entities;

namespace Shop.Api.Dtos;

// Для Customer поле ігнорується: профіль береться з токена.
// Для Staff і Admin обов'язкове.
public record CreateOrderDto(
    [Range(1, int.MaxValue)] int? CustomerId);

public record AddOrderItemDto(
    [Range(1, int.MaxValue)] int ProductId,
    [Range(1, 100)] int Quantity);

public record UpdateOrderItemDto(
    [Range(1, 100)] int Quantity);

public record OrderItemDto(
    int Id,
    int ProductId,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal Total);

public record OrderListItemDto(
    int Id,
    int CustomerId,
    string CustomerName,
    DateTime CreatedAt,
    OrderStatus Status,
    int ItemsCount,
    decimal Total);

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

public class OrderQuery : PageQuery
{
    public OrderStatus? Status { get; set; }
    public int? CustomerId { get; set; }

    /// <summary>За замовчуванням спочатку нові.</summary>
    public bool Desc { get; set; } = true;
}

/// <summary>
/// Проєкція Order → OrderListItemDto. Це дерево виразу, а не звичайний метод,
/// тому EF Core бачить, які поля потрібні, і сам будує JOIN та підрахунок.
/// </summary>
public static class OrderProjections
{
    public static readonly Expression<Func<Order, OrderListItemDto>> ListItem =
        o => new OrderListItemDto(
            o.Id,
            o.CustomerId,
            o.Customer.FullName,
            o.CreatedAt,
            o.Status,
            o.Items.Count,
            o.Items.Sum(i => i.Quantity * i.UnitPrice));
}
