using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ObiKargo.Api.Tests;

/// <summary>
/// CLAUDE.md promises that error titles and details are Turkish and safe to show to a user. The framework default
/// for model validation is an English title without any detail, so a client could only say "something went wrong".
/// </summary>
public class ProblemDetailsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly string[] EnglishFragments = ["The ", "must ", "field", "is not a valid", "One or more validation"];

    [Fact]
    public async Task Model_validation_failure_is_a_Turkish_problem_with_a_detail()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/public/orders", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("Girdiğiniz bilgilerde hatalar var.", body.RootElement.GetProperty("title").GetString());
        Assert.Equal("Lütfen işaretli alanları düzeltip tekrar deneyin.", body.RootElement.GetProperty("detail").GetString());

        var fields = body.RootElement.GetProperty("errors").EnumerateObject().ToList();
        Assert.NotEmpty(fields);
        foreach (var field in fields)
        {
            foreach (var message in field.Value.EnumerateArray())
            {
                var text = message.GetString()!;
                var english = EnglishFragments.FirstOrDefault(fragment => text.Contains(fragment, StringComparison.OrdinalIgnoreCase));
                Assert.True(english is null, $"{field.Name}: '{text}' still contains '{english}'.");
            }
        }
    }

    [Fact]
    public async Task Field_messages_are_Turkish()
    {
        // No tripId in the body: the missing number binds to 0, so the range message is the one that applies.
        var response = await factory.CreateClient().PostAsJsonAsync("/api/public/orders", new
        {
            sender = new { fullName = "Ayşe Yılmaz", phone = "05320000000", email = "ayse" },
            payment = new { cardHolder = "Ayşe Yılmaz", cardNumber = "1", expiry = "13/27", cvv = "1a" },
        });

        using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var errors = body.RootElement.GetProperty("errors");
        Assert.Equal("Sefer 1 ile 2147483647 arasında olmalıdır.", errors.GetProperty("TripId")[0].GetString());
        Assert.Equal("E-posta geçerli bir e-posta adresi değil.", errors.GetProperty("Sender.Email")[0].GetString());
        Assert.Equal("Kart numarası en az 12 karakter olmalıdır.", errors.GetProperty("Payment.CardNumber")[0].GetString());
        Assert.Equal("Son kullanma tarihi istenen biçimde değil.", errors.GetProperty("Payment.Expiry")[0].GetString());
        Assert.Equal("CVV istenen biçimde değil.", errors.GetProperty("Payment.Cvv")[0].GetString());
        // No receiver in the body: its fields are named in Turkish, not by their C# names.
        Assert.Equal("Ad soyad alanı zorunludur.", errors.GetProperty("Receiver.FullName")[0].GetString());
        Assert.Equal("Telefon alanı zorunludur.", errors.GetProperty("Receiver.Phone")[0].GetString());
    }

    [Theory]
    [InlineData("/api/admin/auth/me", HttpStatusCode.Unauthorized, "Bu işlem için giriş yapmanız gerekiyor.")]
    [InlineData("/api/admin/auth/olmayan-uç", HttpStatusCode.NotFound, "İstediğiniz kaynak bulunamadı.")]
    public async Task Framework_error_pages_have_a_Turkish_title(string path, HttpStatusCode status, string title)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal(title, body.RootElement.GetProperty("title").GetString());
    }
}
