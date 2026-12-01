using BuildingBlocks.Observability;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservability("api-gateway");

// Authentication is enforced by each service; the gateway forwards the bearer token unchanged
builder
	   .Services
	   .AddReverseProxy()
	   .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.AddRateLimiter(rateLimiterOptions =>
{
    rateLimiterOptions.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Every caller (signed-in user, else client IP) gets its own budget
    rateLimiterOptions.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        RateLimitPartition.GetFixedWindowLimiter(CallerKey(ctx), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 300,
            Window = TimeSpan.FromSeconds(10),
            QueueLimit = 0
        }));

    // Stricter budget for routes that write orders (see "RateLimiterPolicy" in appsettings)
    rateLimiterOptions.AddPolicy("fixed", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(CallerKey(ctx), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 30,
            Window = TimeSpan.FromSeconds(10),
            QueueLimit = 0
        }));
});

// /health reports every downstream service (configured under HealthChecks:Services)
var healthChecks = builder.Services.AddHealthChecks();
foreach (var service in builder.Configuration.GetSection("HealthChecks:Services").GetChildren())
    healthChecks.AddUrlGroup(new Uri(service.Value!), name: service.Key, timeout: TimeSpan.FromSeconds(5));

var app = builder.Build();

app.UseObservability();

// Must run before the proxy so routes with a "RateLimiterPolicy" are throttled
app.UseRateLimiter();

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
}).DisableRateLimiting();

app.MapReverseProxy();

app.Run();

// Hash of the bearer token (one bucket per signed-in session), or the client IP for anonymous calls
static string CallerKey(HttpContext ctx)
{
    var authorization = ctx.Request.Headers.Authorization.ToString();
    if (!string.IsNullOrEmpty(authorization))
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(authorization)))[..32];
    return ctx.Connection.RemoteIpAddress?.ToString() ?? "anonymous";
}
