
using BuildingBlocks.Behaviors;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;
using System.Reflection;

namespace Ordering.Application;

public static class DependencyInjection
{
	public static IServiceCollection AddApplicationService
		(this IServiceCollection services, IConfiguration configuration)
	{
		services.AddMediatR(config =>
		{
			config.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly());
			config.AddOpenBehavior(typeof(ValidationBehavior<,>));
			config.AddOpenBehavior(typeof(LoggingBehavior<,>));
		});

		services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

		services.AddFeatureManagement();

		// The message broker (with its EF Core inbox/outbox) is registered in
		// Ordering.Infrastructure, because it needs the ApplicationDbContext.

		return services;
	}
}
