
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Api.Dtos;
using Shop.Api.Errors;
using Shop.Api.Extensions;
using Shop.DAL.Data;
using Shop.DAL.Entities;

namespace Shop.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class OrdersController : ControllerBase
{
    private readonly AppDbContext _context;

    public OrdersController(AppDbContext context)
    {
        _context = context;
    }

    private bool IsManager =>
        User.IsInRole("Admin") || User.IsInRole("Staff");

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // GET: api/orders
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResult<OrderListDto>>> GetAll(
        [FromQuery] PageQuery paging,
        [FromQuery] int? customerId,
        [FromQuery] OrderStatus? status)
    {
        var query = _context.Orders
            .AsQueryable();

        if (!IsManager)
        {
            query = query.Where(o =>
                o.Customer.UserId == CurrentUserId);
        }

        if (customerId.HasValue)
            query = query.Where(o => o.CustomerId == customerId.Value);

        if (status.HasValue)
            query = query.Where(o => o.Status == status.Value);

        var totalCount = await query.CountAsync();

        var orders = await query
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Select(o => new OrderListDto(
                o.Id,
                o.CustomerId,
                o.Customer.FullName,
                o.CreatedAt,
                o.Status))
            .ToPageAsync(paging.Page, paging.PageSize);

        return Ok(new PagedResult<OrderListDto>(
            orders, paging.Page, paging.PageSize, totalCount));
    }

    // GET: api/me/orders
    [HttpGet("/api/me/orders")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResult<OrderListDto>>> GetMine(
        [FromQuery] PageQuery paging)
    {
        var customerId = await _context.Customers
            .Where(c => c.UserId == CurrentUserId)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync();

        if (customerId == null)
        {
            return Ok(new PagedResult<OrderListDto>(
                [], paging.Page, paging.PageSize, 0));
        }

        var query = _context.Orders
            .Where(o => o.CustomerId == customerId.Value)
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Select(o => new OrderListDto(
                o.Id,
                o.CustomerId,
                o.Customer.FullName,
                o.CreatedAt,
                o.Status));

        var totalCount = await query.CountAsync();

        var items = await query.ToPageAsync(
            paging.Page, paging.PageSize);

        return Ok(new PagedResult<OrderListDto>(
            items, paging.Page, paging.PageSize, totalCount));
    }

    // GET: api/orders/5
    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDetailsDto>> GetById(int id)
    {
        var order = await LoadOrderDetails(id);
        await EnsureOwner(order);

        return Ok(BuildOrderDetails(order));
    }

    // POST: api/orders
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<OrderDetailsDto>> Create(
        [FromBody] CreateOrderDto dto)
    {
        int customerId;

        if (IsManager)
        {
            if (dto.CustomerId == null || dto.CustomerId <= 0)
            {
                ModelState.AddModelError(
                    nameof(dto.CustomerId),
                    "Для створення замовлення вкажіть CustomerId.");

                return ValidationProblem();
            }

            customerId = dto.CustomerId.Value;
        }
        else
        {
            var ownCustomerId = await _context.Customers
                .Where(c => c.UserId == CurrentUserId)
                .Select(c => (int?)c.Id)
                .FirstOrDefaultAsync();

            if (ownCustomerId == null)
                throw new ForbiddenException(
                    "Обліковий запис не має профілю клієнта.");

            customerId = ownCustomerId.Value;
        }

        var customerExists = await _context.Customers
            .AnyAsync(c => c.Id == customerId);

        if (!customerExists)
            throw new NotFoundException("Клієнта", customerId);

        if (dto.Items == null || dto.Items.Count == 0)
            throw new BusinessRuleException(
                "Замовлення повинно містити хоча б один товар.");

        if (dto.Items.Any(i => i.Quantity <= 0))
            throw new BusinessRuleException(
                "Кількість товару повинна бути більшою за нуль.");

        if (dto.Items.GroupBy(i => i.ProductId).Any(g => g.Count() > 1))
            throw new BusinessRuleException(
                "Один товар не можна додавати двічі. Змініть його кількість.");

        var order = new Order
        {
            CustomerId = customerId,
            CreatedAt = DateTime.UtcNow,
            Status = OrderStatus.New
        };

        foreach (var item in dto.Items)
        {
            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == item.ProductId);

            if (product == null)
                throw new NotFoundException("Товар", item.ProductId);

            if (!product.IsActive)
                throw new BusinessRuleException(
                    $"Товар {product.Name} неактивний.");

            if (product.Stock < item.Quantity)
                throw new BusinessRuleException(
                    $"Недостатньо товару {product.Name} на складі.");

            order.Items.Add(new OrderItem
            {
                ProductId = product.Id,
                Quantity = item.Quantity,
                UnitPrice = product.Price
            });
        }

        _context.Orders.Add(order);
        await _context.SaveChangesAsync();

        var createdOrder = await LoadOrderDetails(order.Id);

        return CreatedAtAction(
            nameof(GetById),
            new { id = order.Id },
            BuildOrderDetails(createdOrder));
    }

    // POST: api/orders/5/items
    [HttpPost("{orderId:int}/items")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> AddItem(
        int orderId,
        [FromBody] CreateOrderItemDto dto)
    {
        var order = await FindOrderAsync(orderId);
        EnsureNew(order);

        if (dto.Quantity <= 0)
            throw new BusinessRuleException(
                "Кількість повинна бути більшою за нуль.");

        var product = await _context.Products
            .FirstOrDefaultAsync(p => p.Id == dto.ProductId);

        if (product == null)
            throw new NotFoundException("Товар", dto.ProductId);

        if (!product.IsActive)
            throw new BusinessRuleException("Товар неактивний.");

        if (product.Stock < dto.Quantity)
            throw new BusinessRuleException(
                "Недостатньо товару на складі.");

        if (order.Items.Any(i => i.ProductId == dto.ProductId))
            throw new ConflictException(
                "Цей товар уже є в замовленні. Змініть його кількість.");

        order.Items.Add(new OrderItem
        {
            ProductId = product.Id,
            Quantity = dto.Quantity,
            UnitPrice = product.Price
        });

        await _context.SaveChangesAsync();

        return Ok(BuildOrderDetails(
            await LoadOrderDetails(orderId)));
    }

    // PUT: api/orders/5/items/2
    [HttpPut("{orderId:int}/items/{itemId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateItem(
        int orderId,
        int itemId,
        [FromBody] UpdateOrderItemDto dto)
    {
        var order = await FindOrderAsync(orderId);
        EnsureNew(order);

        var item = order.Items.FirstOrDefault(i => i.Id == itemId);

        if (item == null)
            throw new NotFoundException("Позицію замовлення", itemId);

        if (dto.Quantity <= 0)
            throw new BusinessRuleException(
                "Кількість повинна бути більшою за нуль.");

        var product = await _context.Products
            .FirstOrDefaultAsync(p => p.Id == item.ProductId);

        if (product == null)
            throw new NotFoundException("Товар", item.ProductId);

        if (product.Stock < dto.Quantity)
            throw new BusinessRuleException(
                "Недостатньо товару на складі.");

        item.Quantity = dto.Quantity;

        await _context.SaveChangesAsync();

        return NoContent();
    }

    // DELETE: api/orders/5/items/2
    [HttpDelete("{orderId:int}/items/{itemId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteItem(
        int orderId,
        int itemId)
    {
        var order = await FindOrderAsync(orderId);
        EnsureNew(order);

        var item = order.Items.FirstOrDefault(i => i.Id == itemId);

        if (item == null)
            throw new NotFoundException("Позицію замовлення", itemId);

        _context.OrderItems.Remove(item);
        await _context.SaveChangesAsync();

        return NoContent();
    }

    // POST: api/orders/5/confirm
    [Authorize(Policy = "StaffOnly")]
    [HttpPost("{id:int}/confirm")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Confirm(int id)
    {
        var order = await _context.Orders.FindAsync(id);

        if (order == null)
            throw new NotFoundException("Замовлення", id);

        if (order.Status != OrderStatus.New)
            throw new ConflictException(
                "Підтвердити можна лише нове замовлення.");

        order.Status = OrderStatus.Confirmed;
        await _context.SaveChangesAsync();

        return NoContent();
    }

    // POST: api/orders/5/ship
    [Authorize(Policy = "StaffOnly")]
    [HttpPost("{id:int}/ship")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Ship(int id)
    {
        var order = await _context.Orders.FindAsync(id);

        if (order == null)
            throw new NotFoundException("Замовлення", id);

        if (order.Status != OrderStatus.Confirmed)
            throw new ConflictException(
                "Відправити можна лише підтверджене замовлення.");

        order.Status = OrderStatus.Shipped;
        await _context.SaveChangesAsync();

        return NoContent();
    }

    // POST: api/orders/5/cancel
    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(int id)
    {
        var order = await FindOrderAsync(id);

        if (order.Status != OrderStatus.New &&
            order.Status != OrderStatus.Confirmed)
        {
            throw new ConflictException(
                "Скасувати можна лише нове або підтверджене замовлення.");
        }

        order.Status = OrderStatus.Cancelled;
        await _context.SaveChangesAsync();

        return NoContent();
    }

    // Пошук замовлення з перевіркою власника
    private async Task<Order> FindOrderAsync(int id)
    {
        var order = await _context.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null)
            throw new NotFoundException("Замовлення", id);

        await EnsureOwner(order);

        return order;
    }

    private Task EnsureOwner(Order order)
    {
        if (IsManager)
            return Task.CompletedTask;

        if (!order.Customer.UserId.HasValue ||
            order.Customer.UserId.Value != CurrentUserId)
        {
            throw new ForbiddenException(
                "Це замовлення належить іншому клієнту.");
        }

        return Task.CompletedTask;
    }

    private static void EnsureNew(Order order)
    {
        if (order.Status != OrderStatus.New)
            throw new ConflictException(
                "Змінювати позиції можна лише в новому замовленні.");
    }

    private async Task<Order> LoadOrderDetails(int id)
    {
        var order = await _context.Orders
            .Include(o => o.Customer)
            .Include(o => o.Items)
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null)
            throw new NotFoundException("Замовлення", id);

        return order;
    }

    private static OrderDetailsDto BuildOrderDetails(Order order)
    {
        var items = order.Items.Select(i => new OrderItemDto(
            i.Id,
            i.ProductId,
            i.Product.Name,
            i.Quantity,
            i.UnitPrice,
            i.Quantity * i.UnitPrice
        )).ToList();

        return new OrderDetailsDto(
            order.Id,
            order.CustomerId,
            order.Customer.FullName,
            order.Customer.Phone,
            order.Customer.DeliveryAddress,
            order.CreatedAt,
            order.Status,
            items,
            items.Sum(i => i.Total));
    }
}
