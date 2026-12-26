using FruitStore.Api.Dtos;
using FruitStore.Data;
using FruitStore.Interfaces;
using FruitStore.Models;
using FruitStore.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Api.Controllers;

[Route("api/admin/orders")]
public class AdminOrdersController : AdminApiControllerBase
{
    private readonly AppDbContext _context;
    private readonly IOrderRepository _orderRepo;
    private readonly IWhatsAppMessageService _whatsApp;
    private readonly StoreMailer _mailer;

    public AdminOrdersController(AppDbContext context, IOrderRepository orderRepo, IWhatsAppMessageService whatsApp, StoreMailer mailer)
    {
        _mailer = mailer;
        _whatsApp = whatsApp;
        _context = context;
        _orderRepo = orderRepo;
    }

    /// <summary>Orders, newest first. The status filter is applied in the database (before paging).</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<OrderListItemDto>>> List(
        [FromQuery] string? status, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] bool paymentReview = false)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);

        var query = _context.Orders.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<OrderStatus>(status, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
                return InvalidStatus();
            query = query.Where(o => o.Status == parsed);
        }

        if (paymentReview) query = query.Where(o => o.PaymentStatus == PaymentStatus.AwaitingReview);

        // An order number, or part of the customer's name or phone.
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().TrimStart('#');
            var id = int.TryParse(s, out var n) ? n : -1;
            query = query.Where(o => o.Id == id || o.ShippingFullName.Contains(s) || o.ShippingPhone.Contains(s));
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
        return ToDetail(order);
    }

    [HttpPut("{id:int}/status")]
    public async Task<ActionResult<OrderDetailDto>> UpdateStatus(int id, [FromBody] UpdateOrderStatusRequest request)
    {
        if (!Enum.TryParse<OrderStatus>(request.Status, ignoreCase: true, out var status) || !Enum.IsDefined(status))
            return InvalidStatus();

        var order = await _orderRepo.GetByIdAsync(id);
        if (order == null) return NotFound();

        if (order.Status != status)
        {
            if (!await _orderRepo.TryUpdateStatusAsync(id, status))
                return Problem(statusCode: StatusCodes.Status409Conflict, title: order.IsPaymentClear
                    ? "لا يمكن تغيير حالة طلب ملغي." : "أكّد وصول التحويل الأول، أو خلّي الدفع عند الاستلام.");
            await _mailer.OrderStatusChangedAsync(id);
        }
        return ToDetail((await _orderRepo.GetByIdAsync(id))!);
    }

    [HttpGet("{id:int}/payment-proof")]
    public async Task<IActionResult> PaymentProof(int id, [FromServices] ImageService images)
    {
        var name = await _context.Orders.Where(o => o.Id == id).Select(o => o.PaymentProofFile).FirstOrDefaultAsync();
        return images.FindPrivate(name) is { } f ? PhysicalFile(f.Path, f.ContentType) : NotFound();
    }

    [HttpPost("{id:int}/payment")]
    public async Task<ActionResult<OrderDetailDto>> DecidePayment(
        int id, [FromBody] PaymentDecisionRequest request, [FromServices] PaymentService payments)
    {
        if (!Enum.TryParse<PaymentDecision>(request.Decision, ignoreCase: true, out var decision) || !Enum.IsDefined(decision))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "القرار غير صحيح.",
                detail: $"القيم المسموحة: {string.Join(", ", Enum.GetNames<PaymentDecision>())}");
        if (await _orderRepo.GetByIdAsync(id) == null) return NotFound();
        if (!await payments.DecideAsync(id, decision, request.Reason, User.Identity?.Name))
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "حالة الدفع اتغيّرت. حدّث الطلب.");
        return ToDetail((await _orderRepo.GetByIdAsync(id))!);
    }

    private OrderDetailDto ToDetail(Order order) =>
        order.ToDetailDto(Request, _whatsApp.BuildReadyForPickupWhatsAppUrl(order).Url);

    private ActionResult InvalidStatus() =>
        Problem(statusCode: StatusCodes.Status400BadRequest,
            title: "حالة الطلب غير صحيحة.",
            detail: $"القيم المسموحة: {string.Join(", ", Enum.GetNames<OrderStatus>())}");
}
