using System.Net;
using System.Text.RegularExpressions;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Insurance;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Infrastructure.Email;

namespace ObiKargo.Api.Tests;

/// <summary>
/// The confirmation e-mail as a document. Mail clients drop style sheets, scripts and class attributes, so the tests
/// pin what makes the mail readable everywhere (inline styles, table layout, absolute links) and the facts it must
/// carry. Pure: the order is built in memory, nothing touches the database.
/// </summary>
public class OrderConfirmationEmailTests
{
    // 3 December 2026 is a Thursday. Both instants are UTC; the mail shows Turkey time (UTC+3).
    private static readonly DateTime DepartureUtc = new(2026, 12, 3, 3, 30, 0, DateTimeKind.Utc);
    private static readonly DateTime ArrivalUtc = new(2026, 12, 3, 10, 15, 0, DateTimeKind.Utc);

    private const string TrackingNumber = "OBK2611289001";

    /// <summary>An order whose navigation properties are loaded the way the booking service loads them.</summary>
    private static Order SampleOrder(bool insured = false)
    {
        var istanbul = new City { Id = 40, PlateCode = 34, Name = "İstanbul" };
        var ankara = new City { Id = 7, PlateCode = 6, Name = "Ankara" };
        var company = new Company { Id = 1, Name = "Kuzey Yolculuk", Slug = "kuzey-yolculuk" };

        return new Order
        {
            TrackingNumber = TrackingNumber,
            CustomerId = 1,
            CompanyId = company.Id,
            TripId = 1,
            FromStopId = 5,
            ToStopId = 9,
            Status = OrderStatus.Paid,
            ReceiverFullName = "Can Öztürk",
            ReceiverPhone = "5550000012",
            DeclaredPrice = 129.10m,
            TotalPrice = 159m,
            ExtrasJson = insured ? OrderExtras.Serialize(InsuranceCatalog.Resolve([InsuranceCatalog.Damage])!) : null,
            Customer = new Customer
            {
                Id = 1,
                FullName = "Elif <Yılmaz>",
                Phone = "5550000011",
                Email = "elif@example.com",
            },
            Company = company,
            FromStop = new TripStop
            {
                Id = 5,
                DepartureAt = DepartureUtc,
                Station = new Station
                {
                    Id = 5,
                    Name = "Esenler Otogar",
                    District = new District { Id = 3, Name = "Bayrampaşa", CityId = istanbul.Id, City = istanbul },
                },
            },
            ToStop = new TripStop
            {
                Id = 9,
                ArrivalAt = ArrivalUtc,
                Station = new Station
                {
                    Id = 9,
                    Name = "Ankara Otogarı (AŞTİ)",
                    District = new District { Id = 8, Name = "Yenimahalle", CityId = ankara.Id, City = ankara },
                },
            },
            Cargo = new Cargo { DeclaredKg = 5, DeclaredDesi = 10, Description = "Koli" },
        };
    }

    /// <summary>The mail as a reader sees it: entities decoded, tags removed, runs of spaces folded.</summary>
    private static string Text(EmailMessage message)
    {
        var withoutTags = Regex.Replace(message.HtmlBody, "<[^>]+>", " ");
        return Regex.Replace(WebUtility.HtmlDecode(withoutTags), @"\s+", " ");
    }

    [Fact]
    public void The_senders_copy_goes_to_the_customer_and_names_the_order_in_its_subject()
    {
        var mail = OrderConfirmationEmail.Build(SampleOrder());

        Assert.Equal("elif@example.com", mail.To);
        Assert.Equal($"ObiKargo siparişiniz alındı: {TrackingNumber}", mail.Subject);
        Assert.Contains("Merhaba Elif <Yılmaz>,", Text(mail));
        Assert.Contains("Kargo siparişiniz alındı ve ödemeniz onaylandı.", Text(mail));
    }

    [Fact]
    public void The_mail_carries_every_fact_of_the_order()
    {
        var text = Text(OrderConfirmationEmail.Build(SampleOrder()));

        Assert.Contains(TrackingNumber, text);
        Assert.Contains("TESLİM EDECEĞİNİZ İSTASYON", text);
        Assert.Contains("Esenler Otogar", text);
        Assert.Contains("Bayrampaşa / İstanbul", text);
        Assert.Contains("VARIŞ İSTASYONU", text);
        Assert.Contains("Ankara Otogarı (AŞTİ)", text);
        Assert.Contains("Yenimahalle / Ankara", text);
        Assert.Contains("Kuzey Yolculuk", text);
        Assert.Contains("Can Öztürk", text);
        Assert.Contains("5 kg, 10 desi", text);
        Assert.Contains("159,00 TL", text);
        Assert.Contains("destek@obikargo.co", text);
    }

    [Fact]
    public void The_plain_text_alternative_carries_the_same_facts_as_wrapped_plain_lines()
    {
        var text = OrderConfirmationEmail.Build(SampleOrder()).TextBody;

        // The same facts the HTML card shows: the number, the tracking URL, the route, both stations, both
        // names, the declared weight and the price.
        Assert.Contains(TrackingNumber, text);
        Assert.Contains($"https://obikargo.co/gonderi-sorgula/{TrackingNumber}", text);
        Assert.Contains("Güzergâh: İstanbul → Ankara", text);
        Assert.Contains("Esenler Otogar, Bayrampaşa / İstanbul", text);
        Assert.Contains("Ankara Otogarı (AŞTİ), Yenimahalle / Ankara", text);
        Assert.Contains("Merhaba Elif <Yılmaz>,", text);
        Assert.Contains("Firma: Kuzey Yolculuk", text);
        Assert.Contains("Alıcı: Can Öztürk", text);
        Assert.Contains("5 kg, 10 desi", text);
        Assert.Contains("Ödenen tutar: 159,00 TL", text);
        Assert.Contains("06:30", text);
        Assert.Contains("13:15", text);
        Assert.Contains("Perşembe, 3 Aralık 2026", text);
        Assert.Contains("destek@obikargo.co", text);

        // Plain text: names arrive decoded (no entities) and nothing of the card's markup leaks in.
        Assert.DoesNotContain("&lt;", text);
        Assert.DoesNotContain("&gt;", text);
        Assert.DoesNotContain("style=", text);
        Assert.DoesNotContain("<td", text);

        // Every line stays inside the 78 columns that survive the wire untouched.
        Assert.All(text.Split('\n'), line => Assert.True(line.Length <= 78, line));
    }

    [Fact]
    public void Times_are_Turkey_time_with_Turkish_date_words()
    {
        var text = Text(OrderConfirmationEmail.Build(SampleOrder()));

        Assert.Contains("06:30", text);
        Assert.Contains("Perşembe, 3 Aralık 2026", text);
        Assert.Contains("13:15", text);
    }

    [Fact]
    public void The_tracking_button_links_to_the_tracking_page_and_every_link_is_absolute()
    {
        var html = OrderConfirmationEmail.Build(SampleOrder()).HtmlBody;

        var links = Regex.Matches(html, @"href=""([^""]+)""").Select(m => m.Groups[1].Value).ToList();

        var trackingLink = Assert.Single(links, l => l.Contains("/gonderi-sorgula/"));
        Assert.Equal($"https://obikargo.co/gonderi-sorgula/{TrackingNumber}", trackingLink);
        Assert.All(links, link => Assert.True(link.StartsWith("https://obikargo.co/") || link.StartsWith("mailto:"), link));
        Assert.Contains("Gönderiyi takip et", Text(OrderConfirmationEmail.Build(SampleOrder())));
    }

    [Fact]
    public void Insurance_is_listed_only_when_it_was_bought()
    {
        var plain = Text(OrderConfirmationEmail.Build(SampleOrder()));
        var insured = Text(OrderConfirmationEmail.Build(SampleOrder(insured: true)));

        Assert.DoesNotContain("Hasar güvencesi", plain);
        Assert.DoesNotContain("29,90 TL", plain);
        Assert.Contains("Hasar güvencesi", insured);
        Assert.Contains("29,90 TL", insured);
    }

    [Fact]
    public void Names_from_the_order_are_HTML_encoded()
    {
        var html = OrderConfirmationEmail.Build(SampleOrder()).HtmlBody;

        Assert.Contains("Elif &lt;Yılmaz&gt;", html);
        Assert.DoesNotContain("Elif <Yılmaz>", html);
        Assert.Contains("Merhaba Elif <Yılmaz>,", Text(OrderConfirmationEmail.Build(SampleOrder())));
    }

    [Fact]
    public void The_mail_uses_no_script_or_image_and_holds_together_without_its_style_sheet()
    {
        var html = OrderConfirmationEmail.Build(SampleOrder()).HtmlBody;

        Assert.StartsWith("<!DOCTYPE html>", html);
        Assert.Contains("<html lang=\"tr\">", html);
        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("<img", html);

        // The one style sheet only stacks the journey on a phone (and eases the tracking number in on the narrowest);
        // without it the two columns stay side by side.
        var first = html.IndexOf("<style", StringComparison.Ordinal);
        Assert.True(first >= 0, "the stacking rule is missing");
        Assert.Equal(first, html.LastIndexOf("<style", StringComparison.Ordinal));
        Assert.True(first < html.IndexOf("<body", StringComparison.Ordinal));
        Assert.Contains("@media screen and (max-width:480px)", html);
        Assert.Contains("@media screen and (max-width:340px)", html);

        // Everything else is inline: no element of the layout depends on the style sheet. (The Outlook comment is left
        // out: its cell is only a frame.)
        var markup = Regex.Replace(html, @"<!--.*?-->", string.Empty, RegexOptions.Singleline);
        var tags = Regex.Matches(markup, @"<(?:td|div|p|h1|a|table)\b[^>]*>").Select(m => m.Value).ToList();
        Assert.NotEmpty(tags);
        Assert.All(tags, tag => Assert.Contains("style=\"", tag));

        // The card is fluid up to 600 pixels and shrinks with a phone; only Outlook, which ignores max-width, gets a
        // fixed width.
        Assert.Contains("width=\"100%\" align=\"center\"", html);
        Assert.Contains("max-width:600px", html);
        Assert.Contains("<!--[if mso]><table role=\"presentation\" width=\"600\"", html);
    }

    [Fact]
    public void Labels_are_written_in_Turkish_capitals_so_no_client_has_to_uppercase_them()
    {
        var html = OrderConfirmationEmail.Build(SampleOrder()).HtmlBody;

        Assert.Contains("TAKİP NUMARASI", html);
        Assert.Contains("TESLİM EDECEĞİNİZ İSTASYON", html);
        Assert.Contains("VARIŞ İSTASYONU", html);
        // An "i" without its dot would be the result of uppercasing without Turkish rules.
        Assert.DoesNotContain("TAKIP", html);
        Assert.DoesNotContain("TESLIM", html);
        Assert.DoesNotContain("text-transform", html);
    }

    [Fact]
    public void The_receivers_copy_goes_to_the_receiver_and_names_the_sender()
    {
        var mail = OrderConfirmationEmail.BuildReceiverCopy(SampleOrder(), "can@example.com");
        var text = Text(mail);

        Assert.Equal("can@example.com", mail.To);
        Assert.Equal($"Size ObiKargo ile bir kargo gönderildi: {TrackingNumber}", mail.Subject);
        Assert.Contains("Merhaba Can Öztürk,", text);
        Assert.Contains("Elif <Yılmaz> size ObiKargo ile bir kargo gönderdi", text);
        Assert.Contains("GÖNDERİLDİĞİ İSTASYON", text);
        Assert.DoesNotContain("TESLİM EDECEĞİNİZ İSTASYON", text);
        Assert.Contains("teslim alabilirsiniz", text);
        Assert.DoesNotContain("teslim istasyonuna getirin", text);
        Assert.DoesNotContain("tartılıp ölçülür", text);
    }
}
