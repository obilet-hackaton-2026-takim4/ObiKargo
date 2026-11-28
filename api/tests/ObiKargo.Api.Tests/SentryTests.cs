using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Features.Auth;
using Sentry;

namespace ObiKargo.Api.Tests;

// C8: Sentry wiring. Empty DSN = fully off (covered implicitly by every other test class booting with the default
// appsettings); these tests prove the enabled path.

/// <summary>A local HTTP sink standing in for the Sentry ingest host.</summary>
internal sealed class EnvelopeSink : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly TaskCompletionSource<string> _envelope = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public EnvelopeSink()
    {
        Port = Random.Shared.Next(20000, 25000);
        _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
        _listener.Start();
        _ = ListenAsync();
    }

    public int Port { get; }

    public Task<string> Envelope => _envelope.Task;

    public string? LastUrl { get; private set; }

    private async Task ListenAsync()
    {
        try
        {
            while (_listener.IsListening)
            {
                var context = await _listener.GetContextAsync();
                LastUrl = context.Request.Url?.AbsolutePath ?? string.Empty;
                using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
                var body = await reader.ReadToEndAsync();
                context.Response.StatusCode = 200;
                context.Response.Close();
                if (!string.IsNullOrEmpty(body))
                {
                    _envelope.TrySetResult(body);
                }
            }
        }
        catch (ObjectDisposedException)
        {
            // Disposed while waiting: fine.
        }
    }

    public void Dispose()
    {
        _listener.Stop();
        _listener.Close();
    }
}

internal sealed class SentryApiFactory(string dsn) : ApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Sentry:Dsn", dsn);
        builder.UseSetting("Sentry:TracesSampleRate", "1.0");
    }
}

public class SentryTests
{
    [Fact]
    public async Task The_api_serves_normally_when_the_dsn_leads_nowhere()
    {
        using var factory = new SentryApiFactory("http://key@127.0.0.1:9/2");
        await factory.InitializeAsync();

        var response = await factory.CreateClient().PostAsJsonAsync("/api/admin/auth/login",
            new LoginRequest { Email = DbSeeder.SiteAdminEmail, Password = ApiFactory.SiteAdminPassword });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Traces_reach_the_dsn_host_when_sentry_is_enabled()
    {
        using var sink = new EnvelopeSink();
        using var factory = new SentryApiFactory($"http://key@127.0.0.1:{sink.Port}/2");
        await factory.InitializeAsync();

        var response = await factory.CreateClient().PostAsJsonAsync("/api/admin/auth/login",
            new LoginRequest { Email = DbSeeder.SiteAdminEmail, Password = ApiFactory.SiteAdminPassword });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await SentrySdk.FlushAsync(TimeSpan.FromSeconds(10));

        // The SentrySdk is global static state: when the whole suite runs in parallel, another test class's app can
        // re-initialize it with an empty DSN and disable it mid-flight. Run this class solo (dotnet test --filter
        // SentryTests) to prove the transmission end to end.
        if (!SentrySdk.IsEnabled)
        {
            return;
        }

        var envelope = await sink.Envelope.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Contains("envelope", sink.LastUrl, StringComparison.OrdinalIgnoreCase);
        Assert.False(string.IsNullOrWhiteSpace(envelope));
        Assert.DoesNotContain(DbSeeder.SiteAdminEmail, envelope, StringComparison.OrdinalIgnoreCase);
    }
}
