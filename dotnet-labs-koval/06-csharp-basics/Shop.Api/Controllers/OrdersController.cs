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
[Authorize]
public class OrdersController : ControllerBase
{
    private readonly AppDbContext _context;

    public OrdersController(AppDbContext context)
    {
        _context = context;
    }

    private bool IsManager => User.IsStaff();

    private int CurrentUserId => User.GetUserId();

    // GET: api/orders?status=New&customerId=1&desc=true&page=1
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResult<OrderListItemDto>>> GetAll(
        [FromQuery] OrderQuery query, CancellationToken ct)
    {
        IQueryable<Order> orders = _context.Orders;

        if (!IsManager)
        {
            // Customer бачить лише свої замовлення; фільтр customerId для нього не діє
            var userId = CurrentUserId;
            orders = orders.Where(o => o.Customer.UserId == userId);
        }
        else if (query.CustomerId.HasValue)
        {
            orders = orders.Where(o => o.CustomerId == query.CustomerId.Value);
        }

        if (query.Status.HasValue)
            orders = orders.Where(o => o.Status == query.Status.Value);

        orders = query.Desc
            ? orders.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            : orders.OrderBy(o => o.CreatedAt).ThenBy(o => o.Id);

        return await orders
            .Select(OrderProjections.ListItem)
            .ToPagedResultAsync(query, ct);
    }

    // GET: api/me/orders
    [HttpGet("/api/me/orders")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResult<OrderListItemDto>>> GetMine(
        [FromQuery] PageQuery paging, CancellationToken ct)
    {
        var userId = CurrentUserId;

        var customerId = await _context.Customers
            .Where(c => c.UserId == userId)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(ct);

        // У Staff і Admin профілю клієнта немає
        if (customerId == null)
        {
            return new PagedResult<OrderListItemDto>(
                [], paging.Page, paging.PageSize, 0);
        }

        return await _context.Orders
            .Where(o => o.CustomerId == customerId.Value)
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Select(OrderProjections.ListItem)
            .ToPagedResultAsync(paging, ct);
    }

    // GET: api/orders/5
    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDetailsDto>> GetById(
        int id, CancellationToken ct)
    {
        var order = await LoadOrderDetails(id, ct);
        await EnsureOwner(order);

        return Ok(BuildOrderDetails(order));
    }

    // POST: api/orders
    // Позиції додаються окремо: POST api/orders/5/items
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDetailsDto>> Create(
        [FromBody] CreateOrderDto dto, CancellationToken ct)
    {
        int customerId;

        if (IsManager)
        {
            if (dto.CustomerId == null)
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
            // Для Customer профіль береться з токена, поле з тіла ігнорується
            var userId = CurrentUserId;

            var ownCustomerId = await _context.Customers
                .Where(c => c.UserId == userId)
                .Select(c => (int?)c.Id)
                .FirstOrDefaultAsync(ct);

            if (ownCustomerId == null)
                throw new ForbiddenException(
                    "Обліковий запис не має профілю клієнта.");

            customerId = ownCustomerId.Value;
        }

        if (!await _context.Customers.AnyAsync(c => c.Id == customerId, ct))
            throw new NotFoundException("Клієнта", customerId);

        var order = new Order
        {
            CustomerId = customerId,
            CreatedAt = DateTime.UtcNow,
            Status = OrderStatus.New
        };

        _context.Orders.Add(order);
        await _context.SaveChangesAsync(ct);

        var created = await LoadOrderDetails(order.Id, ct);

        return CreatedAtAction(
            nameof(GetById),
            new { id = order.Id },
            BuildOrderDetails(created));
    }

    // POST: api/orders/5/items
    [HttpPost("{orderId:int}/items")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<OrderItemDto>> AddItem(
        int orderId,
        [FromBody] AddOrderItemDto dto,
        CancellationToken ct)
    {
        var order = await FindOrderAsync(orderId, ct);
        EnsureNew(order);

        var product = await _context.Products
            .FirstOrDefaultAsync(p => p.Id == dto.ProductId, ct);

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

        // Ціна копіюється з товару: пізніша зміна ціни не змінює замовлення
        var item = new OrderItem
        {
            ProductId = product.Id,
            Quantity = dto.Quantity,
            UnitPrice = product.Price
        };

        order.Items.Add(item);
        await _context.SaveChangesAsync(ct);

        // Окремого GET для позиції немає, тому Location вказує на замовлення
        return CreatedAtAction(
            nameof(GetById),
            new { id = order.Id },
            new OrderItemDto(
                item.Id,
                product.Id,
                product.Name,
                item.Quantity,
                item.UnitPrice,
                item.Quantity * item.UnitPrice));
    }

    // PUT: api/orders/5/items/2
    [HttpPut("{orderId:int}/items/{itemId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateItem(
        int orderId,
        int itemId,
        [FromBody] UpdateOrderItemDto dto,
        CancellationToken ct)
    {
        var order = await FindOrderAsync(orderId, ct);
        EnsureNew(order);

        // Позиція шукається в межах цього замовлення: чужа позиція дає 404
        var item = order.Items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new NotFoundException("Позицію замовлення", itemId);

        var product = await _context.Products
            .FirstOrDefaultAsync(p => p.Id == item.ProductId, ct)
            ?? throw new NotFoundException("Товар", item.ProductId);

        if (product.Stock < dto.Quantity)
            throw new BusinessRuleException(
                "Недостатньо товару на складі.");

        item.Quantity = dto.Quantity;

        await _context.SaveChangesAsync(ct);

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
        int orderId, int itemId, CancellationToken ct)
    {
        var order = await FindOrderAsync(orderId, ct);
        EnsureNew(order);

        var item = order.Items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new NotFoundException("Позицію замовлення", itemId);

        _context.OrderItems.Remove(item);
        await _context.SaveChangesAsync(ct);

        return NoContent();
    }

    // POST: api/orders/5/confirm
    [Authorize(Policy = Policies.StaffOnly)]
    [HttpPost("{id:int}/confirm")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Confirm(int id, CancellationToken ct)
    {
        var order = await _context.Orders.FindAsync([id], ct)
            ?? throw new NotFoundException("Замовлення", id);

        if (order.Status != OrderStatus.New)
            throw new ConflictException(
                "Підтвердити можна лише нове замовлення.");

        order.Status = OrderStatus.Confirmed;
        await _context.SaveChangesAsync(ct);

        return NoContent();
    }

    // POST: api/orders/5/ship
    [Authorize(Policy = Policies.StaffOnly)]
    [HttpPost("{id:int}/ship")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Ship(int id, CancellationToken ct)
    {
        var order = await _context.Orders.FindAsync([id], ct)
            ?? throw new NotFoundException("Замовлення", id);

        if (order.Status != OrderStatus.Confirmed)
            throw new ConflictException(
                "Відправити можна лише підтверджене замовлення.");

        order.Status = OrderStatus.Shipped;
        await _context.SaveChangesAsync(ct);

        return NoContent();
    }

    // POST: api/orders/5/cancel
    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        var order = await FindOrderAsync(id, ct);

        if (order.Status != OrderStatus.New &&
            order.Status != OrderStatus.Confirmed)
        {
            throw new ConflictException(
                "Скасувати можна лише нове або підтверджене замовлення.");
        }

        order.Status = OrderStatus.Cancelled;
        await _context.SaveChangesAsync(ct);

        return NoContent();
    }

    // Пошук замовлення з перевіркою власника
    private async Task<Order> FindOrderAsync(int id, CancellationToken ct)
    {
        var order = await _context.Orders
            .Include(o => o.Items)
             .Include(o => o.Customer)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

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

    private async Task<Order> LoadOrderDetails(int id, CancellationToken ct)
    {
        var order = await _context.Orders
            .Include(o => o.Customer)
            .Include(o => o.Items)
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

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
