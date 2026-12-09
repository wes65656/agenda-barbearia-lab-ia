using System.Threading.RateLimiting;
using AgendaBarbearia.Agenda;
using AgendaBarbearia.Agenda.Application;

namespace AgendaBarbearia.Web.Features.Agenda;

internal static class AgendaRegistration
{
    internal const string BookingIpPolicy = "booking-ip";

    public static IServiceCollection AddAgenda(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<BusinessSchedule>();
        services.AddSingleton<BookingAbuseGuard>();
        services.AddScoped<BookingEligibility>();
        services.AddScoped<AgendaQueries>();
        services.AddScoped<CreateBooking>();
        services.AddScoped<CreateBlock>();
        services.AddScoped<ReleaseAgendaOccupancy>();
        services.AddSingleton<BookingContactRetentionService>();
        services.AddHostedService(provider => provider.GetRequiredService<BookingContactRetentionService>());
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(BookingIpPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(5),
                    QueueLimit = 0,
                    AutoReplenishment = true
                }));
        });

        return services;
    }
}
