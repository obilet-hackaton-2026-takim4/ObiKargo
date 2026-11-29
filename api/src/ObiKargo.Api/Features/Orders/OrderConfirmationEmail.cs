using System.Globalization;
using System.Net;
using System.Text;
using ObiKargo.Api.Common;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Insurance;
using ObiKargo.Api.Infrastructure.Email;

namespace ObiKargo.Api.Features.Orders;

/// <summary>
/// The purchase confirmation sent to the sender and, when the order carries the receiver's address, to the receiver (A6).
/// The receiver's copy carries the same details, worded for them: their own greeting, the sender named, and no
/// instruction to bring the parcel or settle a price difference.
/// </summary>
/// <remarks>
/// A complete HTML document that relies on nothing but inline styles and layout tables: mail clients strip style
/// sheets, scripts, class attributes and most images, so the brand mark is set in type and every element carries its
/// own style. Every mail also carries a plain-text alternative built from the same facts, so a client that shows no
/// HTML still reads the order.
/// </remarks>
public static class OrderConfirmationEmail
{
    /// <summary>Public address of the customer site. The mail's one call to action leads to the tracking page.</summary>
    private const string SiteUrl = "https://obikargo.co";

    // Type and colours are the customer site's (web/src/index.css): the brand blues, the orange accent, grey text.
    private const string Font = "'Plus Jakarta Sans',-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,sans-serif";
    private const string Page = "#f3f5f9";
    private const string White = "#ffffff";
    private const string Ink = "#111827";
    private const string Text = "#374151";
    private const string Muted = "#6b7280";
    private const string Faint = "#9ca3af";
    private const string Line = "#e5e7eb";
    private const string Hairline = "#f0f1f4";
    private const string Footer = "#f9fafb";
    private const string BrandDeep = "#1d42d8";
    private const string Brand = "#2554eb";
    private const string BrandTint = "#eff5ff";
    private const string BrandTintLine = "#dbe8fe";
    private const string BrandInk = "#1b2f7d";
    private const string AccentTint = "#fff6ed";
    private const string Accent = "#f26a14";
    private const string AccentInk = "#7c2d12";
    private const string AccentWordmark = "#cf4a0e";
    private const string AccentWordmarkOnBrand = "#fb8a3c";

    // The wording of the mail, shared by the HTML card and the plain-text alternative where they say the same
    // thing, so the two parts of one mail cannot drift apart.
    private const string TrackingLabel = "Takip numarası";
    private const string TrackAction = "Gönderiyi takip et";
    private const string RouteLabel = "Güzergâh";
    private const string ArrivalLabel = "Varış istasyonu";
    private const string DepartureHint = "Otobüsün kalkışı (TSİ)";
    private const string ArrivalHint = "Tahmini varış (TSİ)";
    private const string PaidAmountLabel = "Ödenen tutar";
    private const string SignOff = "İyi günler dileriz,";
    private const string SupportPrefix = "Sorularınız için: ";
    private const string SupportMail = "destek@obikargo.co";
    private const string HackathonNote =
        "ObiKargo bir hackathon projesidir; ödeme adımı örnektir ve kartınızdan ücret çekilmez.";

    /// <summary>Columns the plain-text part wraps its prose at: 78 columns travel every mail hop untouched, and
    /// two stay spare for the quote marker a replying client prefixes.</summary>
    private const int TextWidth = 76;

    private static readonly string[] Months =
    [
        "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık",
    ];

    /// <summary>Indexed by <see cref="DayOfWeek"/>, which counts the week from Sunday.</summary>
    private static readonly string[] Weekdays = ["Pazar", "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi"];

    /// <summary>
    /// The sender's copy. Requires Customer, Company, Cargo and both stops with <c>Station.District.City</c> loaded.
    /// </summary>
    public static EmailMessage Build(Order order) =>
        Compose(
            order,
            new Reader(
                To: order.Customer.Email,
                Greeting: $"Merhaba {Html(order.Customer.FullName)},",
                Lead: "Kargo siparişiniz alındı ve ödemeniz onaylandı. Kargonuzu aşağıdaki sefere kaydettik.",
                DropOffLabel: "Teslim edeceğiniz istasyon",
                Note: "Lütfen kargonuzu otobüsün kalkışından önce teslim istasyonuna getirin. Gişede kargonuz tartılıp ölçülür; " +
                      "beyan ettiğiniz değerden farklıysa aradaki ücret tahsil ya da kartınıza iade edilir.",
                Subject: $"ObiKargo siparişiniz alındı: {order.TrackingNumber}",
                Why: "Bu e-postayı ObiKargo'da yaptığınız sipariş nedeniyle aldınız."));

    /// <summary>
    /// The receiver's copy. They neither bring the parcel nor pay, so nothing tells them to: the station the parcel
    /// leaves from is named from their side, and the note says where they collect it. The details are otherwise the
    /// sender's. <paramref name="recipient"/> is the receiver's address, which the order does not store. Needs the
    /// same loaded navigation properties as <see cref="Build"/>.
    /// </summary>
    public static EmailMessage BuildReceiverCopy(Order order, string recipient) =>
        Compose(
            order,
            new Reader(
                To: recipient,
                Greeting: $"Merhaba {Html(order.ReceiverFullName)},",
                Lead: $"{Html(order.Customer.FullName)} size ObiKargo ile bir kargo gönderdi; kargo aşağıdaki seferle yola çıkacak.",
                DropOffLabel: "Gönderildiği istasyon",
                Note: "Kargonuz varış istasyonuna ulaştığında oradan teslim alabilirsiniz.",
                Subject: $"Size ObiKargo ile bir kargo gönderildi: {order.TrackingNumber}",
                Why: "Bu e-postayı size ObiKargo ile gönderilen bir kargo nedeniyle aldınız."));

    /// <summary>Everything in the e-mail that depends on who reads it.</summary>
    private sealed record Reader(
        string To,
        string Greeting,
        string Lead,
        string DropOffLabel,
        string Note,
        string Subject,
        string Why);

    /// <summary>
    /// One layout for both copies: <paramref name="reader"/> holds the lines that address the reader, the facts come
    /// from the order. Both alternatives of the mail, the HTML card and the plain-text part, are built here from the
    /// same values, so they cannot disagree.
    /// </summary>
    private static EmailMessage Compose(Order order, Reader reader)
    {
        var from = order.FromStop;
        var to = order.ToStop;
        var depart = Local(from.DepartureAt);
        var arrive = Local(to.ArrivalAt);
        var trackingUrl = $"{SiteUrl}/gonderi-sorgula/{Uri.EscapeDataString(order.TrackingNumber)}";

        var rows = new List<(string Label, string Value)>
        {
            ("Firma", order.Company.Name),
            ("Alıcı", order.ReceiverFullName),
            ("Beyan edilen", $"{Number(order.Cargo.DeclaredKg)} kg, {Number(order.Cargo.DeclaredDesi)} desi"),
        };
        rows.AddRange(OrderExtras.Insurances(order.ExtrasJson)
            .Select(i => (i.Name, $"{Number(i.Fee, "0.00")} TL")));

        // The one amount both bodies state; computed once so the HTML card and the text part cannot disagree.
        var total = $"{Number(order.TotalPrice, "0.00")} TL";

        // What an inbox shows under the subject: the number, the route and the arrival day.
        var preheader = Html(
            $"Takip numarası {order.TrackingNumber} · {from.Station.District.City.Name} → {to.Station.District.City.Name}" +
            $" · Varış: {arrive.Date}");

        var sb = new StringBuilder(6 * 1024);
        sb.Append("<!DOCTYPE html>\n<html lang=\"tr\">\n<head>\n");
        sb.Append("<meta charset=\"utf-8\">\n");
        sb.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        // Mail clients that darken pages are asked to keep the colours as they are written here.
        sb.Append("<meta name=\"color-scheme\" content=\"light\">\n");
        sb.Append("<meta name=\"supported-color-schemes\" content=\"light\">\n");
        sb.Append($"<title>{Html(reader.Subject)}</title>\n");
        // The only rule that is not inline: on a phone the two stations of the journey stack instead of sharing a row.
        // A client that drops style sheets keeps the side-by-side columns, which is what Outlook shows anyway.
        sb.Append("  <style>\n");
        sb.Append("    @media screen and (max-width:480px) {\n");
        sb.Append($"      .stop {{ display:block; width:auto !important; }}\n");
        sb.Append("      .stop-first { border-right:0 !important; border-bottom:1px solid " + Line + "; }\n");
        sb.Append("    }\n");
        // On the narrowest phones (320 px) the tracking number is set a little smaller so that it stays on one line.
        sb.Append("    @media screen and (max-width:340px) {\n");
        sb.Append("      .track-number { font-size:19px !important; letter-spacing:0.3px !important; }\n");
        sb.Append("    }\n");
        sb.Append("  </style>\n");
        sb.Append("</head>\n");

        sb.Append($"<body style=\"margin:0;padding:0;background-color:{Page};font-family:{Font};-webkit-text-size-adjust:100%\">\n");
        // The preview line is hidden in the opened mail; the blank padding keeps the inbox from reading on into the mail.
        sb.Append("  <div style=\"display:none;font-size:1px;line-height:1px;max-height:0;max-width:1px;opacity:0;overflow:hidden\">");
        sb.Append(preheader).Append(new string('\u00A0', 300)).Append("</div>\n");

        sb.Append($"  <table role=\"presentation\" width=\"100%\" cellspacing=\"0\" cellpadding=\"0\" border=\"0\" style=\"background-color:{Page}\">\n");
        sb.Append("    <tr>\n      <td align=\"center\" style=\"padding:24px 12px\">\n");
        // Outlook's Word engine ignores max-width, so it alone gets a fixed 600 pixel cell around the card. Every other
        // client receives a fluid table that never grows past 600 pixels and shrinks with the screen of a phone.
        sb.Append("        <!--[if mso]><table role=\"presentation\" width=\"600\" cellspacing=\"0\" cellpadding=\"0\" border=\"0\"><tr><td><![endif]-->\n");
        sb.Append("        <table role=\"presentation\" width=\"100%\" align=\"center\" cellspacing=\"0\" cellpadding=\"0\" border=\"0\"" +
                  $" style=\"width:100%;max-width:600px;background-color:{White};border:1px solid {Line};border-radius:14px;overflow:hidden\">\n");

        // Brand band. The mark is set in type because mail clients do not reliably show SVG or external images.
        sb.Append("          <tr>\n");
        sb.Append($"            <td style=\"background-color:{BrandDeep};padding:20px 28px\">\n");
        sb.Append(Div($"font-size:22px;line-height:28px;font-weight:800;letter-spacing:-0.3px;color:{White}",
            $"Obi<span style=\"color:{AccentWordmarkOnBrand}\">Kargo</span>"));
        sb.Append(Div($"margin-top:2px;font-size:13px;line-height:18px;color:{BrandTintLine}",
            "Otobüslerin boş bagajıyla kargo"));
        sb.Append("            </td>\n          </tr>\n");

        // Greeting.
        sb.Append("          <tr>\n            <td style=\"padding:28px 28px 0\">\n");
        sb.Append($"              <h1 style=\"margin:0;font-size:20px;line-height:28px;font-weight:700;color:{Ink}\">{reader.Greeting}</h1>\n");
        sb.Append($"              <p style=\"margin:8px 0 0;font-size:15px;line-height:23px;color:{Text}\">{reader.Lead}</p>\n");
        sb.Append("            </td>\n          </tr>\n");

        // The tracking number and the call to action.
        sb.Append("          <tr>\n            <td style=\"padding:20px 28px 0\">\n");
        sb.Append($"              <table role=\"presentation\" width=\"100%\" cellspacing=\"0\" cellpadding=\"0\" style=\"background-color:{BrandTint};border:1px solid {BrandTintLine};border-radius:12px\">\n");
        sb.Append("                <tr>\n                  <td align=\"center\" style=\"padding:18px 20px\">\n");
        sb.Append(Caption(UpperTr(TrackingLabel), brand: true));
        // break-all is the safety valve on the narrowest phones: should the number still not fit, it wraps and the card
        // never widens.
        sb.Append(
            $"<div class=\"track-number\" style=\"margin-top:4px;font-size:24px;line-height:30px;font-weight:800;letter-spacing:0.5px;word-break:break-all;color:{BrandInk}\">" +
            Html(order.TrackingNumber) + "</div>");
        // The colour sits on a cell, not on the link, so the button also keeps its shape in Outlook.
        sb.Append("                    <table role=\"presentation\" cellspacing=\"0\" cellpadding=\"0\" align=\"center\" style=\"margin-top:14px\">\n");
        sb.Append($"                      <tr>\n                        <td style=\"background-color:{Brand};border-radius:8px\">" +
                  $"<a href=\"{trackingUrl}\" style=\"display:inline-block;padding:12px 22px;font-family:{Font};" +
                  $"font-size:14px;line-height:20px;font-weight:700;color:#ffffff;text-decoration:none\">{TrackAction}</a>" +
                  "</td>\n                      </tr>\n                    </table>\n");
        sb.Append("                  </td>\n                </tr>\n              </table>\n");
        sb.Append("            </td>\n          </tr>\n");

        // The journey: where the parcel is handed over and where it is collected, side by side.
        sb.Append("          <tr>\n            <td style=\"padding:20px 28px 0\">\n");
        sb.Append($"              <table role=\"presentation\" width=\"100%\" cellspacing=\"0\" cellpadding=\"0\" style=\"border:1px solid {Line};border-radius:12px\">\n                <tr>\n");
        sb.Append(Stop(reader.DropOffLabel, from, depart, DepartureHint, rightBorder: true));
        sb.Append(Stop(ArrivalLabel, to, arrive, ArrivalHint, rightBorder: false));
        sb.Append("                </tr>\n              </table>\n");
        sb.Append("            </td>\n          </tr>\n");

        // The facts of the order.
        sb.Append("          <tr>\n            <td style=\"padding:20px 28px 0\">\n");
        sb.Append("              <table role=\"presentation\" width=\"100%\" cellspacing=\"0\" cellpadding=\"0\" style=\"border-collapse:collapse\">\n");
        foreach (var (label, value) in rows)
        {
            sb.Append($"                <tr>\n{Cell($"padding:10px 0;border-bottom:1px solid {Hairline};font-size:14px;line-height:20px;color:{Muted}", Html(label))}\n" +
                      $"{Cell($"padding:10px 0;border-bottom:1px solid {Hairline};font-size:14px;line-height:20px;font-weight:600;color:{Ink}", Html(value), right: true)}\n                </tr>\n");
        }
        sb.Append("                <tr>\n");
        sb.Append(Cell($"padding:14px 0 0;font-size:14px;line-height:20px;font-weight:700;color:{Ink}", PaidAmountLabel));
        sb.Append(Cell($"padding:12px 0 0;font-size:18px;line-height:24px;font-weight:800;color:{BrandDeep}",
            Html(total), right: true));
        sb.Append("\n                </tr>\n              </table>\n");
        sb.Append("            </td>\n          </tr>\n");

        // What the reader has to know before the trip.
        sb.Append("          <tr>\n            <td style=\"padding:20px 28px 0\">\n");
        sb.Append($"              <table role=\"presentation\" width=\"100%\" cellspacing=\"0\" cellpadding=\"0\" style=\"background-color:{AccentTint};border-left:4px solid {Accent};border-radius:8px\">\n");
        sb.Append($"                <tr>\n                  <td style=\"padding:14px 18px;font-size:14px;line-height:22px;color:{AccentInk}\">{reader.Note}</td>\n                </tr>\n              </table>\n");
        sb.Append("            </td>\n          </tr>\n");

        // Sign-off.
        sb.Append("          <tr>\n            <td style=\"padding:24px 28px 28px\">\n");
        sb.Append($"              <p style=\"margin:0;font-size:15px;line-height:23px;color:{Text}\">{SignOff}<br>" +
                  Wordmark(AccentWordmark) + "</p>\n");
        sb.Append("            </td>\n          </tr>\n");

        // Footer: why the mail arrived, where to ask, and what kind of project this is.
        sb.Append($"          <tr>\n            <td style=\"padding:18px 28px;background-color:{Footer};border-top:1px solid {Line}\">\n");
        sb.Append($"              <p style=\"margin:0;font-size:13px;line-height:20px;color:{Muted}\">{reader.Why}</p>\n");
        sb.Append($"              <p style=\"margin:6px 0 0;font-size:13px;line-height:20px;color:{Muted}\">{SupportPrefix}" +
                  $"<a href=\"mailto:{SupportMail}\" style=\"color:{Brand};text-decoration:none\">{SupportMail}</a></p>\n");
        sb.Append($"              <p style=\"margin:8px 0 0;font-size:12px;line-height:18px;color:{Faint}\">" +
                  $"{HackathonNote}</p>\n");
        sb.Append("            </td>\n          </tr>\n");

        sb.Append("        </table>\n");
        sb.Append("        <!--[if mso]></td></tr></table><![endif]-->\n");
        sb.Append("      </td>\n    </tr>\n  </table>\n</body>\n</html>\n");

        return new EmailMessage(reader.To, reader.Subject, sb.ToString(),
            ComposeText(order, reader, depart, arrive, trackingUrl, rows, total));
    }

    /// <summary>
    /// The plain-text alternative of the mail: the same facts, from the same values the HTML card is built from,
    /// as Turkish prose wrapped to <see cref="TextWidth"/> columns. The reader-dependent lines arrive through
    /// <paramref name="reader"/> and the shared wording through constants, so the two alternatives of one mail
    /// cannot drift apart.
    /// </summary>
    private static string ComposeText(
        Order order,
        Reader reader,
        (string Time, string Date) depart,
        (string Time, string Date) arrive,
        string trackingUrl,
        IReadOnlyList<(string Label, string Value)> rows,
        string total)
    {
        var from = order.FromStop;
        var to = order.ToStop;
        var sb = new StringBuilder(2 * 1024);

        AppendTextLine(sb, Plain(reader.Greeting));
        sb.Append('\n');
        AppendTextLine(sb, Plain(reader.Lead));
        sb.Append('\n');
        AppendTextLine(sb, $"{UpperTr(TrackingLabel)}: {order.TrackingNumber}");
        AppendTextLine(sb, $"{TrackAction}: {trackingUrl}");
        sb.Append('\n');
        AppendTextLine(sb, $"{RouteLabel}: {from.Station.District.City.Name} → {to.Station.District.City.Name}");
        sb.Append('\n');

        AppendTextLine(sb, UpperTr(reader.DropOffLabel));
        AppendTextLine(sb, StationLine(from));
        AppendTextLine(sb, $"{DepartureHint}: {depart.Time}, {depart.Date}");
        sb.Append('\n');
        AppendTextLine(sb, UpperTr(ArrivalLabel));
        AppendTextLine(sb, StationLine(to));
        AppendTextLine(sb, $"{ArrivalHint}: {arrive.Time}, {arrive.Date}");
        sb.Append('\n');

        foreach (var (label, value) in rows)
            AppendTextLine(sb, $"{label}: {value}");
        AppendTextLine(sb, $"{PaidAmountLabel}: {total}");
        sb.Append('\n');
        AppendTextLine(sb, Plain(reader.Note));
        sb.Append('\n');
        AppendTextLine(sb, SignOff);
        AppendTextLine(sb, "ObiKargo");
        sb.Append('\n');
        AppendTextLine(sb, Plain(reader.Why));
        AppendTextLine(sb, $"{SupportPrefix}{SupportMail}");
        AppendTextLine(sb, HackathonNote);

        return sb.ToString();
    }

    /// <summary>Where the bus is: the station with its district and city, as one readable line.</summary>
    private static string StationLine(TripStop stop) =>
        $"{stop.Station.Name}, {stop.Station.District.Name} / {stop.Station.District.City.Name}";

    /// <summary>
    /// Appends one paragraph of the plain-text part, wrapped at <see cref="TextWidth"/> columns and closed with a
    /// newline. Lines break only at spaces, so no word (and no URL) is ever split.
    /// </summary>
    private static void AppendTextLine(StringBuilder sb, string text)
    {
        var column = 0;
        foreach (var word in text.Split(' '))
        {
            if (word.Length == 0)
                continue;

            if (column > 0 && column + 1 + word.Length <= TextWidth)
            {
                sb.Append(' ').Append(word);
                column += 1 + word.Length;
                continue;
            }

            if (column > 0)
                sb.Append('\n');
            sb.Append(word);
            column = word.Length;
        }

        sb.Append('\n');
    }

    /// <summary>One column of the journey: the station, where it is, and when the bus is there.</summary>
    private static string Stop(string label, TripStop stop, (string Time, string Date) moment, string hint, bool rightBorder)
    {
        var border = rightBorder ? $"border-right:1px solid {Line};" : string.Empty;
        var classes = rightBorder ? "stop stop-first" : "stop";
        return
            $"                  <td width=\"50%\" valign=\"top\" class=\"{classes}\" style=\"width:50%;padding:16px 18px;{border}\">\n" +
            Caption(UpperTr(label)) + "\n" +
            Div($"margin-top:6px;font-size:16px;line-height:22px;font-weight:700;color:{Ink}", Html(stop.Station.Name)) + "\n" +
            Div($"margin-top:2px;font-size:13px;line-height:18px;color:{Muted}", Html($"{stop.Station.District.Name} / {stop.Station.District.City.Name}")) + "\n" +
            Div($"margin-top:12px;font-size:20px;line-height:24px;font-weight:800;color:{Brand}", moment.Time) + "\n" +
            Div($"margin-top:4px;font-size:13px;line-height:18px;color:{Text}", moment.Date) + "\n" +
            Div($"margin-top:2px;font-size:12px;line-height:17px;color:{Muted}", hint) + "\n" +
            "                  </td>\n";
    }

    private static string Cell(string style, string content, bool right = false)
    {
        var align = right ? " align=\"right\"" : string.Empty;
        return $"                  <td valign=\"top\"{align} style=\"{style}\">{content}</td>";
    }

    private static string Div(string style, string content) => $"<div style=\"{style}\">{content}</div>";

    /// <summary>A small label above a fact. The text arrives in capitals, see <see cref="UpperTr"/>.</summary>
    private static string Caption(string text, bool brand = false) =>
        Div(brand
                ? $"font-size:12px;line-height:16px;font-weight:700;letter-spacing:0.8px;color:{Brand}"
                : $"font-size:11px;line-height:15px;font-weight:700;letter-spacing:0.8px;color:{Muted}",
            text);

    /// <summary>
    /// Turkish capitals without culture data, which the container may not have: "i" becomes "İ" and "ı" becomes "I".
    /// The labels are written out in capitals instead of using CSS, because a mail client that ignores the language
    /// of the document would turn "istasyon" into "ISTASYON".
    /// </summary>
    private static string UpperTr(string value)
    {
        var letters = value.Replace('i', 'İ').Replace('ı', 'I').ToCharArray();
        for (var k = 0; k < letters.Length; k++)
        {
            letters[k] = char.ToUpperInvariant(letters[k]);
        }

        return new string(letters);
    }

    /// <summary>The wordmark in the colours it has on a light background.</summary>
    private static string Wordmark(string accent) => $"<span style=\"font-weight:800;color:{BrandInk}\">Obi<span style=\"color:{accent}\">Kargo</span></span>";

    private static string Html(string value) => WebUtility.HtmlEncode(value);

    /// <summary>Undoes <see cref="Html"/> for the plain-text part, which has no escape syntax: an entity would be
    /// read as its literal characters.</summary>
    private static string Plain(string value) => WebUtility.HtmlDecode(value);

    /// <summary>Turkish number format without depending on culture data being installed in the container.</summary>
    private static string Number(decimal value, string format = "0.##") =>
        value.ToString(format, CultureInfo.InvariantCulture).Replace('.', ',');

    /// <summary>
    /// Turkey time with the day written in Turkish words, read from fixed name lists so the container needs no
    /// culture data.
    /// </summary>
    private static (string Time, string Date) Local(DateTime? utc)
    {
        if (utc is not { } value)
        {
            return ("-", "-");
        }

        var local = value + IstanbulTime.Offset;
        var day = DateOnly.FromDateTime(local);
        return (
            local.ToString("HH:mm", CultureInfo.InvariantCulture),
            $"{Weekdays[(int)day.DayOfWeek]}, {day.Day} {Months[day.Month - 1]} {day.Year:0000}");
    }
}
