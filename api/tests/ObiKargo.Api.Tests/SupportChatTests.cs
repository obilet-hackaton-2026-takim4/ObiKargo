using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Support;
using ObiKargo.Api.Features.Auth;
using ObiKargo.Api.Infrastructure.Llm;

namespace ObiKargo.Api.Tests;

// C6: the live support chat. The model is a test double; the tool execution behind it is real.

public sealed class FakeLlmClient : ILlmClient
{
    public List<IReadOnlyList<LlmRequestMessage>> Calls { get; } = [];

    public Queue<LlmChatResult> Responses { get; } = [];

    public bool ThrowUnavailable { get; set; }

    public Task<LlmChatResult> ChatAsync(
        IReadOnlyList<LlmRequestMessage> messages,
        IReadOnlyList<LlmTool>? tools = null,
        CancellationToken ct = default)
    {
        Calls.Add(messages);
        if (ThrowUnavailable)
        {
            throw new LlmUnavailableException("fake: provider down");
        }

        return Task.FromResult(Responses.Count > 0 ? Responses.Dequeue() : new LlmChatResult("Anlaşıldı.", []));
    }
}

/// <summary>Boots the API with the LLM client swapped for the fake and a non-empty key, so the model path is live.</summary>
public sealed class ChatApiFactory : ApiFactory
{
    public FakeLlmClient Llm { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Llm:ApiKey", "test-key");
    }

    protected override void ConfigureTestServices(IServiceCollection services)
    {
        foreach (var registration in services.Where(d => d.ServiceType == typeof(ILlmClient)).ToList())
        {
            services.Remove(registration);
        }

        services.AddSingleton<ILlmClient>(Llm);
    }
}

public class SupportChatTests(ChatApiFactory factory) : IClassFixture<ChatApiFactory>
{
    private sealed record TripInfo(int TripId, int FromStopId, int ToStopId);

    private sealed record Booked(int OrderId, string TrackingNumber);

    private static object ChatBody(string content, string sessionId = "session-1") => new
    {
        sessionId,
        messages = new[] { new { role = "user", content } },
    };

    private async Task<Booked> BookAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var trip = await db.Trips
            .Include(t => t.Stops)
            .Where(t => t.Status == TripStatus.Scheduled && t.DepartureAt > DateTime.UtcNow)
            .OrderBy(t => t.DepartureAt)
            .FirstAsync();
        var stops = trip.Stops.OrderBy(s => s.Sequence).ToList();
        var booking = scope.ServiceProvider.GetRequiredService<IOrderBookingService>();
        var result = await booking.BookAsync(new BookingRequest(
            trip.Id, stops[0].Id, stops[^1].Id, 5m, 9m, "Sohbet testi",
            "Chat Gönderen", "5550000001", "chat@example.com", "Chat Alıcı", "5550000002", "4242"));
        Assert.True(result.Succeeded);
        return new Booked(result.Confirmation!.OrderId, result.Confirmation.TrackingNumber);
    }

    private static LlmChatResult TrackToolCall(string trackingNumber) => new(
        "Gönderinizi hemen kontrol ediyorum.",
        [new LlmToolCall("call-1", "track_shipment", JsonSerializer.Serialize(new { trackingNumber }))]);

    private static LlmChatResult TicketToolCall() => new(
        "Talebinizi açıyorum.",
        [new LlmToolCall(
            "call-2",
            "open_ticket",
            JsonSerializer.Serialize(new
            {
                fullName = "Deniz Aksoy",
                email = "deniz@example.com",
                trackingNumber = (string?)null,
                subject = "Gönderim gecikti",
                message = "Kargom henüz teslim edilmedi.",
            }))]);

    [Fact]
    public async Task Chat_runs_the_tracking_tool_and_returns_the_card()
    {
        var booked = await BookAsync();
        factory.Llm.Responses.Enqueue(TrackToolCall(booked.TrackingNumber));
        factory.Llm.Responses.Enqueue(new LlmChatResult("Gönderiniz yolda, yarın teslim edilecek.", []));
        factory.Llm.ThrowUnavailable = false;

        var response = await factory.CreateClient().PostAsJsonAsync("/api/public/support/chat",
            ChatBody($"{booked.TrackingNumber} numaralı gönderim nerede?"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ChatResponse>();
        Assert.Equal("Gönderiniz yolda, yarın teslim edilecek.", body!.Reply);
        Assert.NotNull(body.Tracking);
        Assert.Equal(booked.TrackingNumber, body.Tracking!.TrackingNumber);
        Assert.Null(body.TicketNumber);

        // The model saw the tool's result before answering.
        Assert.True(factory.Llm.Calls.Count >= 2);
        var toolMessage = factory.Llm.Calls[^1].Single(m => m.Role == "tool");
        Assert.Equal("call-1", toolMessage.ToolCallId);
        Assert.Contains(booked.TrackingNumber, toolMessage.Content);
    }

    [Fact]
    public async Task Chat_opens_a_ticket_through_the_tool()
    {
        factory.Llm.Responses.Enqueue(TicketToolCall());
        factory.Llm.Responses.Enqueue(new LlmChatResult("Destek talebiniz oluşturuldu.", []));

        var response = await factory.CreateClient().PostAsJsonAsync("/api/public/support/chat",
            ChatBody("Kargom gecikti, talep açar mısın?"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ChatResponse>();
        Assert.Equal("Destek talebiniz oluşturuldu.", body!.Reply);
        Assert.Matches(@"^DT-\d{6}$", body.TicketNumber!);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ticket = await db.SupportTickets.AsNoTracking().SingleAsync(t => t.TicketNumber == body.TicketNumber);
        Assert.Equal(TicketSource.Chat, ticket.Source);
        Assert.Equal(TicketStatus.Open, ticket.Status);
        Assert.Equal("Gönderim gecikti", ticket.Subject);
    }

    [Fact]
    public async Task Fallback_answers_from_the_tracking_number_when_the_llm_is_down()
    {
        var booked = await BookAsync();
        factory.Llm.ThrowUnavailable = true;

        var response = await factory.CreateClient().PostAsJsonAsync("/api/public/support/chat",
            ChatBody($"{booked.TrackingNumber} numaralı gönderim nerede?"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ChatResponse>();
        Assert.NotNull(body!.Tracking);
        Assert.Equal(booked.TrackingNumber, body.Tracking!.TrackingNumber);
        Assert.Contains("Gönderinizi buldum", body.Reply);
    }

    [Fact]
    public async Task Fallback_reports_unknown_tracking_numbers()
    {
        factory.Llm.ThrowUnavailable = true;

        var response = await factory.CreateClient().PostAsJsonAsync("/api/public/support/chat",
            ChatBody("OBK0000000000 nerede?"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ChatResponse>();
        Assert.Null(body!.Tracking);
        Assert.Contains("bulunamadı", body.Reply);
    }

    [Fact]
    public async Task Fallback_suggests_a_ticket_when_there_is_no_tracking_number()
    {
        factory.Llm.ThrowUnavailable = true;

        var response = await factory.CreateClient().PostAsJsonAsync("/api/public/support/chat",
            ChatBody("Merhaba, kargo göndermek istiyorum."));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ChatResponse>();
        Assert.Null(body!.Tracking);
        Assert.False(string.IsNullOrWhiteSpace(body.Reply));
    }

    [Fact]
    public async Task The_last_message_must_be_from_the_user()
    {
        var body = new { sessionId = "s", messages = new[] { new { role = "assistant", content = "merhaba" } } };

        var response = await factory.CreateClient().PostAsJsonAsync("/api/public/support/chat", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_burst_of_messages_is_rate_limited()
    {
        factory.Llm.ThrowUnavailable = true; // cheapest path; the limiter runs before the model.

        var client = factory.CreateClient();
        var results = new List<HttpStatusCode>();
        for (var i = 0; i < 12; i++)
        {
            var response = await client.PostAsJsonAsync("/api/public/support/chat", ChatBody("Merhaba", sessionId: "burst"));
            results.Add(response.StatusCode);
        }

        Assert.Equal(10, results.Count(r => r == HttpStatusCode.OK));
        Assert.Equal(HttpStatusCode.TooManyRequests, results[^1]);
        Assert.Equal(HttpStatusCode.TooManyRequests, results[^2]);
    }
}
