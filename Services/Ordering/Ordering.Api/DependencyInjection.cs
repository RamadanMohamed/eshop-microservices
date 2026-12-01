using BuildingBlocks.Exceptions.Handler;
using BuildingBlocks.Observability;
using BuildingBlocks.Security;
using Carter;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace Ordering.Api;

public static class DependencyInjection
{
	public static IServiceCollection AddApiService(this IServiceCollection services, IConfiguration configuration)
	{
		services.AddCarter();
		services.AddEShopAuthentication(configuration);
		services.AddExceptionHandler<DomainExceptionHandler>();   // must be registered first
		services.AddExceptionHandler<CustomExceptionHandler>();
		services.AddHealthChecks()
				.AddSqlServer(configuration.GetConnectionString("Database")!);
		return services;
	}
	public static WebApplication UseApiServices(this WebApplication app)
	{
		app.UseObservability();
		app.UseExceptionHandler(_ => { });
		app.UseAuthentication();
		app.UseAuthorization();
		app.MapCarter();
		// Health probes must work without a token (the fallback auth policy would otherwise reject them)
app.MapHealthChecks("/health", new HealthCheckOptions
{
	ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
}).AllowAnonymous();
		return app;
	}
}
