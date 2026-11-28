using System.Globalization;
using System.Net;
using ObiKargo.Api.Common;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Insurance;
using ObiKargo.Api.Infrastructure.Email;

namespace ObiKargo.Api.Features.Orders;

/// <summary>
/// The purchase confirmation sent to the sender and, when the order carries the receiver's address, to the receiver (A6).
/// The receiver's copy carries the same details under a greeting of their own and names the sender.
/// Plain, inline-styled HTML so it renders in every mail client; workstream C may restyle it together with the SMTP sender.
/// </summary>
public static class OrderConfirmationEmail
{
    /// <summary>
    /// The sender's copy. Requires Customer, Company, Cargo and both stops with <c>Station.District.City</c> loaded.
    /// </summary>
    public static EmailMessage Build(Order order) =>
        Compose(
            order,
            order.Customer.Email,
            $"Merhaba {Html(order.Customer.FullName)},",
            "Kargo siparişiniz alındı ve ödemeniz onaylandı.");

    /// <summary>
    /// The receiver's copy: a greeting of their own and one sentence that names the sender, then the sender's details
    /// unchanged. <paramref name="recipient"/> is the receiver's address, which the order does not store. Needs the
    /// same loaded navigation properties as <see cref="Build"/>.
    /// </summary>
    public static EmailMessage BuildReceiverCopy(Order order, string recipient) =>
        Compose(
            order,
            recipient,
            $"Merhaba {Html(order.ReceiverFullName)},",
            $"{Html(order.Customer.FullName)} size ObiKargo ile bir kargo gönderdi; takip numarası aşağıdadır.");

    /// <summary>
    /// One layout for both copies: <paramref name="greeting"/> and <paramref name="lead"/> address the reader,
    /// everything from the details table on is the same.
    /// </summary>
    private static EmailMessage Compose(Order order, string recipient, string greeting, string lead)
    {
        var from = order.FromStop;
        var to = order.ToStop;

        string Place(TripStop stop) =>
            $"{stop.Station.Name}, {stop.Station.District.Name} / {stop.Station.District.City.Name}";

        var insurance = OrderExtras.Insurances(order.ExtrasJson);
        var rows = new List<(string Label, string Value)>
        {
            ("Takip numarası", order.TrackingNumber),
            ("Firma", order.Company.Name),
            ("Teslim edeceğiniz istasyon", Place(from)),
            ("Otobüsün kalkışı", LocalTime(from.DepartureAt)),
            ("Varış istasyonu", Place(to)),
            ("Tahmini varış", LocalTime(to.ArrivalAt)),
            ("Alıcı", order.ReceiverFullName),
            ("Beyan edilen", $"{Number(order.Cargo.DeclaredKg)} kg, {Number(order.Cargo.DeclaredDesi)} desi"),
            ("Ödenen tutar", $"{Number(order.TotalPrice, "0.00")} TL"),
        };
        if (insurance.Count > 0)
        {
            rows.Insert(rows.Count - 1, ("Sigorta", string.Join(", ", insurance.Select(i => i.Name))));
        }

        var table = string.Concat(rows.Select(r =>
            $"<tr><td style=\"padding:6px 12px;color:#555\">{Html(r.Label)}</td>" +
            $"<td style=\"padding:6px 12px;font-weight:600\">{Html(r.Value)}</td></tr>"));

        var body =
            "<div style=\"font-family:Arial,Helvetica,sans-serif;font-size:14px;color:#222;max-width:560px\">" +
            $"<p>{greeting}</p>" +
            $"<p>{lead}</p>" +
            $"<table style=\"border-collapse:collapse\">{table}</table>" +
            "<p>Lütfen kargonuzu otobüsün kalkışından önce teslim istasyonuna getirin. Gişede kargonuz tartılıp ölçülür; " +
            "beyan ettiğiniz değerden farklıysa aradaki ücret tahsil ya da kartınıza iade edilir.</p>" +
            "<p>Gönderinizi takip numaranızla ObiKargo sitesinden sorgulayabilirsiniz.</p>" +
            "<p>İyi günler dileriz,<br>ObiKargo</p>" +
            "</div>";

        return new EmailMessage(recipient, $"ObiKargo siparişiniz alındı: {order.TrackingNumber}", body);
    }

    private static string Html(string value) => WebUtility.HtmlEncode(value);

    /// <summary>Turkish number format without depending on culture data being installed in the container.</summary>
    private static string Number(decimal value, string format = "0.##") =>
        value.ToString(format, CultureInfo.InvariantCulture).Replace('.', ',');

    private static string LocalTime(DateTime? utc) =>
        utc is { } value ? (value + IstanbulTime.Offset).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture) : "-";
}
