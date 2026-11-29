using System.Text;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace ObiKargo.Api.Infrastructure.Email;

/// <summary>
/// Sends e-mail through the SMTP server configured in the "Smtp" section. Program.cs registers this
/// only when Smtp:Host is set; otherwise the application falls back to <see cref="LogEmailSender"/>.
/// Send failures propagate to the caller (OrderBookingService), which logs them; there is no retry.
/// </summary>
public sealed class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    /// <summary>Connect and network I/O timeout, 20 seconds.</summary>
    private const int SmtpTimeoutMs = 20_000;

    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        var settings = options.Value;
        var mime = Build(message, settings);

        // One connection per message: volume is low (order confirmations) and this keeps the sender stateless.
        using var client = new SmtpClient { Timeout = SmtpTimeoutMs };
        try
        {
            await client.ConnectAsync(settings.Host, settings.Port, SecureSocketOptions.StartTlsWhenAvailable, ct);
            if (!string.IsNullOrEmpty(settings.User))
                await client.AuthenticateAsync(settings.User, settings.Password, ct);
            await client.SendAsync(mime, ct);
        }
        finally
        {
            if (client.IsConnected)
                await client.DisconnectAsync(true, ct);
        }
    }

    /// <summary>Maps a domain message to a MIME message. Pure and internal so tests can verify it without a network.</summary>
    internal static MimeMessage Build(EmailMessage message, SmtpOptions options)
    {
        var from = string.IsNullOrEmpty(options.From) ? options.User : options.From;
        // multipart/alternative with the text part first: a client that renders HTML picks the last alternative it
        // understands, while a text-only client or an inbox preview falls back to the first.
        var body = new MultipartAlternative
        {
            Part("plain", message.TextBody),
            Part("html", message.HtmlBody),
        };

        return new MimeMessage(
            [MailboxAddress.Parse(from)],
            [MailboxAddress.Parse(message.To)],
            message.Subject,
            body);
    }

    /// <summary>One alternative of the body, built the same way for both subtypes.</summary>
    private static TextPart Part(string subtype, string content)
    {
        var part = new TextPart(subtype);
        // SetText (not the Text property) also declares charset=utf-8, so Turkish characters survive the wire.
        part.SetText(Encoding.UTF8, content);
        // Base64 is lossless: 7bit/quoted-printable transfer folds long UTF-8 lines and shifts line
        // boundaries. These are small order-confirmation e-mails, so the size overhead is acceptable.
        part.ContentTransferEncoding = ContentEncoding.Base64;
        return part;
    }
}
