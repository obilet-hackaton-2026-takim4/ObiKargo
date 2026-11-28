using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;

namespace ObiKargo.Api.Features.Support;

public sealed record TicketCreationResult(string? TicketNumber, bool UnknownTrackingNumber)
{
    public bool Succeeded => TicketNumber is not null;
}

/// <summary>Creates support tickets, shared by the contact form and the chat's "open ticket" tool.</summary>
public sealed class SupportTicketService(AppDbContext db)
{
    public async Task<TicketCreationResult> CreateAsync(
        CreateTicketRequest request,
        TicketSource source,
        CancellationToken ct = default)
    {
        // A known tracking number ties the ticket to the order's company, so the right team sees it.
        int? orderId = null;
        int? companyId = null;
        string? trackingNumber = null;
        if (!string.IsNullOrWhiteSpace(request.TrackingNumber))
        {
            trackingNumber = request.TrackingNumber.Trim().ToUpperInvariant();
            var order = await db.Orders
                .AsNoTracking()
                .Where(o => o.TrackingNumber == trackingNumber)
                .Select(o => new { o.Id, o.CompanyId })
                .FirstOrDefaultAsync(ct);
            if (order is null)
            {
                return new TicketCreationResult(null, UnknownTrackingNumber: true);
            }

            orderId = order.Id;
            companyId = order.CompanyId;
        }

        var ticket = new SupportTicket
        {
            TicketNumber = await TicketNumberGenerator.GenerateAsync(db, ct),
            Source = source,
            Status = TicketStatus.Open,
            FullName = request.FullName.Trim(),
            Email = request.Email.Trim(),
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            TrackingNumber = trackingNumber,
            OrderId = orderId,
            CompanyId = companyId,
            Subject = request.Subject.Trim(),
            Message = request.Message.Trim(),
            CreatedAt = DateTime.UtcNow,
        };
        db.SupportTickets.Add(ticket);
        await db.SaveChangesAsync(ct);

        return new TicketCreationResult(ticket.TicketNumber, UnknownTrackingNumber: false);
    }
}
