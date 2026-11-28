using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Infrastructure.Auth;

namespace ObiKargo.Api.Features.Admin.Tickets;

public sealed class TicketListQuery : PageQuery
{
    /// <summary>TicketStatus name: Open, InProgress or Resolved.</summary>
    public string? Status { get; set; }
    /// <summary>Matches the ticket number, the tracking number, the name or the e-mail (contains).</summary>
    public string? Search { get; set; }
    /// <summary>Site administrators only; ignored for company users.</summary>
    public int? CompanyId { get; set; }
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
public sealed class TicketsController(AppDbContext db, ICurrentUser currentUser, TimeProvider clock) : ControllerBase
{
    /// <summary>Company users see tickets tied to their own shipments; tickets without a company go to site administrators.</summary>
    [HttpGet]
    [HasPermission(Permissions.TicketsView)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Paged<TicketDto>>> List([FromQuery] TicketListQuery query, CancellationToken ct)
    {
        var tickets = db.SupportTickets.AsNoTracking();
        if (currentUser.ScopeCompanyId(query.CompanyId) is { } scoped)
        {
            tickets = tickets.Where(t => t.CompanyId == scoped);
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (!TryParseStatus(query.Status, out var status))
            {
                ModelState.AddModelError(nameof(query.Status), "Geçersiz durum. Geçerli değerler: Open, InProgress, Resolved.");
                return ValidationProblem(ModelState);
            }

            tickets = tickets.Where(t => t.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            var upper = term.ToUpperInvariant();
            tickets = tickets.Where(t => t.TicketNumber.Contains(upper)
                || (t.TrackingNumber != null && t.TrackingNumber.Contains(upper))
                || t.FullName.Contains(term)
                || t.Email.Contains(term));
        }

        var totalCount = await tickets.CountAsync(ct);
        var items = await Project(tickets
                .OrderBy(t => t.Status == TicketStatus.Resolved ? 1 : 0)
                .ThenByDescending(t => t.CreatedAt)
                .ThenByDescending(t => t.Id)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize))
            .ToListAsync(ct);
        return Ok(new Paged<TicketDto>(items, query.Page, query.PageSize, totalCount));
    }

    /// <summary>
    /// One ticket, in the shape the list returns. Company users get tickets tied to their own shipments; tickets
    /// without a company go to site administrators. A ticket that is not visible is a 404 like a missing one.
    /// </summary>
    [HttpGet("{id:int}")]
    [HasPermission(Permissions.TicketsView)]
    [ProducesResponseType<TicketDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketDto>> Get(int id, CancellationToken ct)
    {
        var companyId = currentUser.ScopeCompanyId(null);
        var ticket = await Project(db.SupportTickets
                .AsNoTracking()
                .Where(t => t.Id == id && (companyId == null || t.CompanyId == companyId)))
            .SingleOrDefaultAsync(ct);
        if (ticket is null)
        {
            return this.NotFoundProblem("Talep bulunamadı", "Bu destek talebine ait bir kayıt yok.");
        }

        return Ok(ticket);
    }

    [HttpPut("{id:int}")]
    [HasPermission(Permissions.TicketsManage)]
    [ProducesResponseType<TicketDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketDto>> Update(int id, [FromBody] UpdateTicketRequest request, CancellationToken ct)
    {
        if (!TryParseStatus(request.Status, out var status))
        {
            ModelState.AddModelError(nameof(request.Status), "Geçersiz durum. Geçerli değerler: Open, InProgress, Resolved.");
            return ValidationProblem(ModelState);
        }

        var companyId = currentUser.ScopeCompanyId(null);
        var ticket = await db.SupportTickets.FirstOrDefaultAsync(t => t.Id == id && (companyId == null || t.CompanyId == companyId), ct);
        if (ticket is null)
        {
            return this.NotFoundProblem("Talep bulunamadı", "Bu destek talebine ait bir kayıt yok.");
        }

        if (status == TicketStatus.Resolved && string.IsNullOrWhiteSpace(request.ResolutionNote) && string.IsNullOrWhiteSpace(ticket.ResolutionNote))
        {
            ModelState.AddModelError(nameof(request.ResolutionNote), "Talebi çözüldü olarak kapatmak için bir yanıt notu yazın.");
            return ValidationProblem(ModelState);
        }

        if (request.ResolutionNote is not null)
        {
            ticket.ResolutionNote = string.IsNullOrWhiteSpace(request.ResolutionNote) ? null : request.ResolutionNote.Trim();
        }

        if (status == TicketStatus.Resolved && ticket.Status != TicketStatus.Resolved)
        {
            ticket.ResolvedAt = clock.GetUtcNow().UtcDateTime;
        }
        else if (status != TicketStatus.Resolved)
        {
            ticket.ResolvedAt = null;
        }

        ticket.Status = status;
        await db.SaveChangesAsync(ct);
        return Ok(await Project(db.SupportTickets.Where(t => t.Id == id)).SingleAsync(ct));
    }

    private static bool TryParseStatus(string? value, out TicketStatus status)
    {
        status = default;
        var trimmed = value?.Trim();
        var name = Enum.GetNames<TicketStatus>().FirstOrDefault(n => string.Equals(n, trimmed, StringComparison.OrdinalIgnoreCase));
        return name is not null && Enum.TryParse(name, out status);
    }

    private static IQueryable<TicketDto> Project(IQueryable<SupportTicket> tickets) =>
        tickets.Select(t => new TicketDto(
            t.Id,
            t.TicketNumber,
            t.Source.ToString(),
            t.Status.ToString(),
            t.FullName,
            t.Email,
            t.Phone,
            t.TrackingNumber,
            t.CompanyId,
            t.Company != null ? t.Company.Name : null,
            t.Subject,
            t.Message,
            t.ResolutionNote,
            t.CreatedAt,
            t.ResolvedAt));
}
