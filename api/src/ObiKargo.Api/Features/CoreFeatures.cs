using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Search;
using ObiKargo.Api.Features.Simulation;
using ObiKargo.Api.Features.Tracking;

namespace ObiKargo.Api.Features;

/// <summary>Registrations for the customer-funnel services owned by workstream A, so Program.cs stays untouched.</summary>
public static class CoreFeatures
{
    public static IServiceCollection AddCoreFeatures(this IServiceCollection services)
    {
        services.AddOptions<SearchOptions>().BindConfiguration(SearchOptions.SectionName);
        services.AddSingleton<ISearchCache, SearchCache>();
        services.AddScoped<ITripSearchService, TripSearchService>();
        services.AddScoped<IOrderBookingService, OrderBookingService>();
        services.AddScoped<IReservationService, ReservationService>();
        services.AddScoped<IOrderCancellationService, OrderCancellationService>();
        services.AddScoped<ITrackingService, TrackingService>();

        services.AddOptions<SimulationOptions>().BindConfiguration(SimulationOptions.SectionName);
        services.AddScoped<SimulationEngine>();

        services.AddOptions<OrderAutoCancelOptions>().BindConfiguration(OrderAutoCancelOptions.SectionName);
        services.AddScoped<OrderAutoCancelEngine>();
        return services;
    }
}
