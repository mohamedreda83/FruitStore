using System.ComponentModel.DataAnnotations;
using FruitStore.Api.Dtos;
using FruitStore.Models;
using FruitStore.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Api.Controllers;

public record SupportMessageDto(
    int Id, string Type, string Status, string Name, string? Phone, string? Email, int? OrderId, string Message,
    DateTime CreatedAt, string? Reply, DateTime? RepliedAt, string? WhatsAppUrl);

public class SupportReplyRequest
{
    [Required(ErrorMessage = "اكتب الرد"), MaxLength(2000, ErrorMessage = "الرد لحد 2000 حرف")]
    public string Reply { get; set; } = string.Empty;
}

/// <summary>Questions and complaints sent from the site's contact page.</summary>
[Route("api/admin/support")]
public class AdminSupportController(SupportService support) : AdminApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<SupportMessageDto>>> List(
        [FromQuery] SupportStatus? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        var query = support.Query(status);
        var total = await query.CountAsync();
        var rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<SupportMessageDto>(rows.Select(ToDto).ToList(), page, pageSize, total);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SupportMessageDto>> Get(int id) =>
        await support.GetAsync(id) is { } m ? ToDto(m) : NotFound();

    [HttpPost("{id:int}/reply")]
    public async Task<ActionResult<SupportMessageDto>> Reply(int id, [FromBody] SupportReplyRequest request)
    {
        if (await support.GetAsync(id) is not { } m) return NotFound();
        await support.ReplyAsync(m, request.Reply);
        return ToDto(m);
    }

    [HttpPost("{id:int}/close")]
    public async Task<ActionResult<SupportMessageDto>> Close(int id)
    {
        if (await support.GetAsync(id) is not { } m) return NotFound();
        await support.CloseAsync(m);
        return ToDto(m);
    }

    private static SupportMessageDto ToDto(SupportMessage m) =>
        new(m.Id, m.Type.ToString(), m.Status.ToString(), m.Name, m.Phone, m.Email, m.OrderId, m.Message,
            m.CreatedAt.AsUtc(), m.Reply, m.RepliedAt.AsUtc(), SupportService.WhatsAppUrl(m));
}
