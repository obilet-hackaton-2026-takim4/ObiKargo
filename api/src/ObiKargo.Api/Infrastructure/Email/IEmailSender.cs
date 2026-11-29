namespace ObiKargo.Api.Infrastructure.Email;

/// <param name="HtmlBody">The styled card of the mail, a complete HTML document.</param>
/// <param name="TextBody">The plain-text alternative of the same mail: the same facts as wrapped lines, no markup,
/// no entities. Every mail carries both, so clients that show no HTML still read the order.</param>
public sealed record EmailMessage(string To, string Subject, string HtmlBody, string TextBody);

/// <summary>
/// Outgoing e-mail. Workstream A calls this after a purchase; workstream C owns the SMTP implementation
/// (config section "Smtp"). Until then <see cref="LogEmailSender"/> only writes to the log.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public string User { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string From { get; set; } = string.Empty;
}

public sealed class LogEmailSender(ILogger<LogEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        logger.LogInformation("E-mail (not sent, SMTP not configured) to {To}: {Subject}", message.To, message.Subject);
        return Task.CompletedTask;
    }
}
