
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace BuildingBlocks.Messaging.MassTransit;

public static class Extentions
{
	public static IServiceCollection AddMessageBroker
		(this IServiceCollection services,
		 IConfiguration configuration,
		 Assembly? assembly = null,
		 Action<IBusRegistrationConfigurator>? configure = null)
	{
		services.AddMassTransit(config =>
		{
			// Queues are named per service ("shipping-order-shipped", "notification-order-shipped", ...).
			// Without the prefix, consumers with the same class name in different services share
			// one queue and compete for messages, so each event reaches only one of them.
			config.SetEndpointNameFormatter(new KebabCaseEndpointNameFormatter(ServicePrefix(), false));

			if (assembly != null)
				config.AddConsumers(assembly);

			// Service-specific setup, e.g. the Entity Framework inbox/outbox in Ordering
			configure?.Invoke(config);

			config.UsingRabbitMq((context, configurator) =>
			{
				configurator.Host(new Uri(configuration["MessageBroker:Host"]!), host =>
				{
					host.Username(configuration["MessageBroker:UserName"]!);
					host.Password(configuration["MessageBroker:Password"]!);
				});
				configurator.ConfigureEndpoints(context);
			});
		});
		return services;
	}

	/// <summary>"Shipping.Api" → "shipping", "Discount.Grpc" → "discount".</summary>
	private static string ServicePrefix()
	{
		var name = Assembly.GetEntryAssembly()?.GetName().Name ?? "service";
		return name.Split('.')[0].ToLowerInvariant();
	}
}
