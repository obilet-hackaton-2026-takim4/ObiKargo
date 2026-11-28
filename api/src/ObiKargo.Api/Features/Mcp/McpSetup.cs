using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace ObiKargo.Api.Features.Mcp;

/// <summary>
/// The MCP server for external AI assistants (workstream C, C14), hosted inside the API at <see cref="Route"/> over
/// Streamable HTTP. It is anonymous on purpose: both tools only return what the public REST endpoints return to anyone,
/// and it falls under the general rate limit like every other path. The live support chat does not use it; it calls the
/// same services directly.
/// </summary>
public static class McpSetup
{
    public const string Route = "/api/public/mcp";

    /// <summary>
    /// Stateless: every request stands on its own, so no per-caller session is kept in memory and the endpoint needs
    /// no sticky routing. The two tools are plain reads and never need to reach back to the client.
    /// </summary>
    public static IServiceCollection AddObiKargoMcp(this IServiceCollection services) =>
        services.AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation { Name = "obikargo", Version = "1.0.0" };
                options.ServerInstructions =
                    "ObiKargo carries parcels between Turkish cities in the luggage space of intercity buses. " +
                    "Use search_trips to find trips and prices and track_shipment to follow a shipment. " +
                    "Names and texts are Turkish, times are Turkey time (UTC+3) and prices are in TRY. " +
                    "Booking and payment happen on https://obikargo.co, not through this server.";
            })
            .WithHttpTransport(transport => transport.SessionMode = HttpServerSessionMode.Stateless)
            .WithTools<ObiKargoMcpTools>()
            .Services;

    public static IEndpointConventionBuilder MapObiKargoMcp(this IEndpointRouteBuilder app) => app.MapMcp(Route);
}
