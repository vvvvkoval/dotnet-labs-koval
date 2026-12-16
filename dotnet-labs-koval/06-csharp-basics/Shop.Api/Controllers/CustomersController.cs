
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Api.Dtos;
using Shop.Api.Errors;
using Shop.Api.Extensions;
using Shop.DAL.Data;

namespace Shop.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "StaffOnly")]
public class CustomersController : ControllerBase
{
    private readonly AppDbContext _context;

    public CustomersController(AppDbContext context)
    {
        _context = context;
    }

    // GET: api/Customers?page=1&pageSize=10
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<CustomerListDto>>> GetAll(
        [FromQuery] PageQuery paging)
    {
        var query = _context.Customers
            .OrderBy(c => c.FullName)
            .ThenBy(c => c.Id)
            .Select(c => new CustomerListDto(
                c.Id,
                c.FullName,
                c.Phone,
                c.DeliveryAddress,
                c.User != null ? c.User.Email : null,
                c.Orders.Count));

        var totalCount = await query.CountAsync();

        var items = await query.ToPageAsync(
            paging.Page, paging.PageSize);

        return Ok(new PagedResult<CustomerListDto>(
            items,
            paging.Page,
            paging.PageSize,
            totalCount));
    }

    // GET: api/Customers/1/orders
    [HttpGet("{id:int}/orders")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<OrderListDto>>> GetCustomerOrders(
        int id,
        [FromQuery] PageQuery paging)
    {
        var customerExists = await _context.Customers
            .AnyAsync(c => c.Id == id);

        if (!customerExists)
            throw new NotFoundException("Клієнта", id);

        var query = _context.Orders
            .Where(o => o.CustomerId == id)
            .OrderByDescending(o => o.CreatedAt)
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
            items,
            paging.Page,
            paging.PageSize,
            totalCount));
    }
}

public record CustomerListDto(
    int Id,
    string FullName,
    string Phone,
    string DeliveryAddress,
    string? Email,
    int OrdersCount);
