using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using ObiKargo.Api.Common;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Shared;
using ObiKargo.Api.Infrastructure.Auth;

namespace ObiKargo.Api.Features.Admin.Tickets;

public sealed class TicketListQuery : PageQuery
{
    /// <summary>TicketStatus name: Open, InProgress or Resolved.</summary>
    public string? Status { get; set; }
}

/// <param name="Source">Chat or ContactForm.</param>
public sealed record TicketDto(
    int Id,
    string TicketNumber,
    string Source,
    string Status,
    string FullName,
    string Email,
    string? Phone,
    string? TrackingNumber,
    int? CompanyId,
    string? CompanyName,
    string Subject,
    string Message,
    string? ResolutionNote,
    DateTime CreatedAt,
    DateTime? ResolvedAt);

public sealed class UpdateTicketRequest
{
    [Required]
    public string Status { get; set; } = string.Empty;

    [MaxLength(4000)]
    public string? ResolutionNote { get; set; }
}

/// <summary>Support tickets opened from the chat widget or the contact form. Owner: workstream C.</summary>
[ApiController]
[Route("api/admin/tickets")]
[Tags("Admin - Tickets")]
public sealed class TicketsController : ControllerBase
{
    /// <summary>Company users see tickets tied to their own shipments; tickets without a company go to site administrators.</summary>
    [HttpGet]
    [HasPermission(Permissions.TicketsView)]
    public ActionResult<Paged<TicketDto>> List([FromQuery] TicketListQuery query)
    {
        var items = SampleData.Tickets();
        return Ok(new Paged<TicketDto>(items, query.Page, query.PageSize, items.Count));
    }

    [HttpPut("{id:int}")]
    [HasPermission(Permissions.TicketsManage)]
    [ProducesResponseType<TicketDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<TicketDto> Update(int id, [FromBody] UpdateTicketRequest request) => Ok(SampleData.Tickets()[0]);
}
