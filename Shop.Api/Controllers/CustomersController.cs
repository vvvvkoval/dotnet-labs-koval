using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Api.Auth;
using Shop.Api.Dtos;
using Shop.Api.Errors;
using Shop.Api.Extensions;
using Shop.DAL.Data;

namespace Shop.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = Policies.StaffOnly)]
public class CustomersController : ControllerBase
{
    private readonly AppDbContext _context;

    public CustomersController(AppDbContext context)
    {
        _context = context;
    }

    // GET: api/customers?page=1&pageSize=10
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<CustomerListDto>>> GetAll(
        [FromQuery] PageQuery paging, CancellationToken ct)
    {
        return await _context.Customers
            .OrderBy(c => c.FullName)
            .ThenBy(c => c.Id)
            .Select(c => new CustomerListDto(
                c.Id,
                c.FullName,
                c.Phone,
                c.DeliveryAddress,
                c.User != null ? c.User.Email : null,
                c.Orders.Count))
            .ToPagedResultAsync(paging, ct);
    }

    // GET: api/customers/1/orders
    [HttpGet("{id:int}/orders")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<OrderListItemDto>>> GetCustomerOrders(
        int id, [FromQuery] PageQuery paging, CancellationToken ct)
    {
        if (!await _context.Customers.AnyAsync(c => c.Id == id, ct))
            throw new NotFoundException("Клієнта", id);

        return await _context.Orders
            .Where(o => o.CustomerId == id)
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Select(OrderProjections.ListItem)
            .ToPagedResultAsync(paging, ct);
    }
}
