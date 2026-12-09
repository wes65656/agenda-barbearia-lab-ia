using System.Net;
using System.Threading.RateLimiting;
using AgendaBarbearia.Agenda;
using AgendaBarbearia.Agenda.Application;

namespace AgendaBarbearia.Web.Features.Agenda;

internal static class AgendaRegistration
{
    internal const string BookingIpPolicy = "booking-ip";

    public static IServiceCollection AddAgenda(this IServiceCollection services, IConfiguration configuration)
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
            var renderIngress = configuration.GetValue<bool>("Demo:RenderIngress");
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(BookingIpPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                GetClientAddress(context, renderIngress),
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

    private static string GetClientAddress(HttpContext context, bool renderIngress)
    {
        // The public Render Free service has no private ingress. Cloudflare sets this header at the edge.
        if (renderIngress &&
            context.Request.Headers.TryGetValue("CF-Connecting-IP", out var header) &&
            header.Count == 1 &&
            IPAddress.TryParse(header[0], out var address))
        {
            return address.ToString();
        }

        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
