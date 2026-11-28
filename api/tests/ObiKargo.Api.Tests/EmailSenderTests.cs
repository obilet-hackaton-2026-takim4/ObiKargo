using Microsoft.Extensions.DependencyInjection;
using MimeKit;
using ObiKargo.Api.Infrastructure.Email;

namespace ObiKargo.Api.Tests;

public class EmailSenderTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // ---- Build (pure mapping, no network) ------------------------------------------------------------------------------

    [Fact]
    public void Build_uses_the_configured_From_address()
    {
        var options = new SmtpOptions { From = "noreply@obikargo.example", User = "smtp-user@relay.example" };

        var built = SmtpEmailSender.Build(new EmailMessage("musteri@ornek.com", "Sipariş onayı", "<p>ok</p>"), options);

        Assert.Equal("noreply@obikargo.example", built.From.Mailboxes.Single().Address);
    }

    [Fact]
    public void Build_falls_back_to_User_as_From_when_From_is_empty()
    {
        var options = new SmtpOptions { From = "", User = "smtp-user@relay.example" };

        var built = SmtpEmailSender.Build(new EmailMessage("musteri@ornek.com", "Sipariş onayı", "<p>ok</p>"), options);

        Assert.Equal("smtp-user@relay.example", built.From.Mailboxes.Single().Address);
    }

    [Fact]
    public void Build_maps_recipient_subject_and_html_body()
    {
        var options = new SmtpOptions { From = "noreply@obikargo.example" };
        var built = SmtpEmailSender.Build(new EmailMessage("ayse@ornek.com", "Sipariş onayı", "<p>Kargonuz yola çıktı.</p>"), options);

        Assert.Equal("ayse@ornek.com", built.To.Mailboxes.Single().Address);
        Assert.Equal("Sipariş onayı", built.Subject);
        var body = Assert.IsType<TextPart>(built.Body);
        Assert.Equal("html", body.ContentType.MediaSubtype);
        Assert.Equal("<p>Kargonuz yola çıktı.</p>", body.Text);
    }

    [Fact]
    public void Build_preserves_Turkish_text_across_mime_serialization()
    {
        var subject = "Sipariş onayı: İzmir → Ankara, tahmini teslim Çarşamba";
        var html = "<p>Sayın Ayşe Yılmaz, 42 ₺ tutarındaki siparişiniz alındı: ağaç, çığlık, özgür, ĞÜŞİÖÇ</p>";

        var built = SmtpEmailSender.Build(new EmailMessage("ayse@ornek.com", subject, html), new SmtpOptions { From = "noreply@obikargo.example" });
        var builtBody = Assert.IsType<TextPart>(built.Body);
        Assert.Equal(ContentEncoding.Base64, builtBody.ContentTransferEncoding);

        // Serialize and re-parse: this is the same byte path a real SMTP transfer would take.
        using var buffer = new MemoryStream();
        built.WriteTo(buffer);
        buffer.Position = 0;
        var reparsed = MimeMessage.Load(buffer);
        var reparsedBody = Assert.IsType<TextPart>(reparsed.Body);
        Assert.Equal(ContentEncoding.Base64, reparsedBody.ContentTransferEncoding);

        Assert.Equal(subject, reparsed.Subject);
        // Base64 is lossless, so only the terminal MIME newline is normalized; internal content must match exactly.
        Assert.Equal(html, reparsedBody.Text.TrimEnd('\r', '\n'));
        Assert.Equal("ayse@ornek.com", reparsed.To.Mailboxes.Single().Address);
    }

    // ---- DI selection (no network: SmtpEmailSender only connects inside SendAsync) -------------------------------------

    [Fact]
    public void Empty_smtp_host_resolves_the_log_sender()
    {
        var withEmptyHost = factory.WithWebHostBuilder(b => b.UseSetting("Smtp:Host", ""));

        using var scope = withEmptyHost.Services.CreateScope();
        Assert.IsType<LogEmailSender>(scope.ServiceProvider.GetRequiredService<IEmailSender>());
    }

    [Fact]
    public void Configured_smtp_host_resolves_the_smtp_sender()
    {
        var withHost = factory.WithWebHostBuilder(b => b.UseSetting("Smtp:Host", "smtp.test.example"));

        using var scope = withHost.Services.CreateScope();
        Assert.IsType<SmtpEmailSender>(scope.ServiceProvider.GetRequiredService<IEmailSender>());
    }

    [Fact]
    public void Configured_cloudflare_endpoint_and_secret_resolve_the_relay_sender()
    {
        var withRelay = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Smtp:Host", "");
            b.UseSetting("CloudflareEmail:Endpoint", "https://worker.example/send");
            b.UseSetting("CloudflareEmail:Secret", "test-secret");
        });

        using var scope = withRelay.Services.CreateScope();
        Assert.IsType<CloudflareEmailSender>(scope.ServiceProvider.GetRequiredService<IEmailSender>());
    }

    [Fact]
    public void Configured_smtp_takes_precedence_over_cloudflare_relay()
    {
        var withBoth = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Smtp:Host", "smtp.test.example");
            b.UseSetting("CloudflareEmail:Endpoint", "https://worker.example/send");
            b.UseSetting("CloudflareEmail:Secret", "test-secret");
        });

        using var scope = withBoth.Services.CreateScope();
        Assert.IsType<SmtpEmailSender>(scope.ServiceProvider.GetRequiredService<IEmailSender>());
    }
}
