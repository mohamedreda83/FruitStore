using FruitStore.Api.Dtos;
using FruitStore.Data;
using FruitStore.Interfaces;
using FruitStore.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Api.Controllers;

[Route("api/admin/orders")]
public class AdminOrdersController : AdminApiControllerBase
{
    private readonly AppDbContext _context;
    private readonly IOrderRepository _orderRepo;

    public AdminOrdersController(AppDbContext context, IOrderRepository orderRepo)
    {
        _context = context;
        _orderRepo = orderRepo;
    }

    /// <summary>Orders, newest first. The status filter is applied in the database (before paging).</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<OrderListItemDto>>> List(
        [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);

        var query = _context.Orders.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<OrderStatus>(status, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
                return InvalidStatus();
            query = query.Where(o => o.Status == parsed);
        }

        var total = await query.CountAsync();
        var rows = await query
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .SelectRows()
            .ToListAsync();

        return new PagedResult<OrderListItemDto>(rows.Select(r => r.ToDto()).ToList(), page, pageSize, total);
    }

    /// <summary>The allowed status values (for a dropdown / filter chips).</summary>
    [HttpGet("statuses")]
    public ActionResult<IEnumerable<string>> Statuses() => Ok(Enum.GetNames<OrderStatus>());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderDetailDto>> Get(int id)
    {
        var order = await _orderRepo.GetByIdAsync(id);
        if (order == null) return NotFound();
        return order.ToDetailDto(Request);
    }

    [HttpPut("{id:int}/status")]
    public async Task<ActionResult<OrderDetailDto>> UpdateStatus(int id, [FromBody] UpdateOrderStatusRequest request)
    {
        if (!Enum.TryParse<OrderStatus>(request.Status, ignoreCase: true, out var status) || !Enum.IsDefined(status))
            return InvalidStatus();

        var order = await _orderRepo.GetByIdAsync(id);
        if (order == null) return NotFound();

        if (order.Status != status && !await _orderRepo.TryUpdateStatusAsync(id, status))
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "لا يمكن تغيير حالة طلب ملغي.");
        return order.ToDetailDto(Request);
    }

    private ActionResult InvalidStatus() =>
        Problem(statusCode: StatusCodes.Status400BadRequest,
            title: "حالة الطلب غير صحيحة.",
            detail: $"القيم المسموحة: {string.Join(", ", Enum.GetNames<OrderStatus>())}");
}
