
using BuildingBlocks.Messaging.MassTransit;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ordering.Application.Data;
using Ordering.Application.Orders.Saga;
using Ordering.Application.Payments;
using Ordering.Infrastructure.Data;
using Ordering.Infrastructure.Payments;
using Ordering.Infrastructure.Data.Interceptors;

namespace Ordering.Infrastructure;

public static class DependencyInjection
{
	public static IServiceCollection AddInfrastructureService(this IServiceCollection services,
														   IConfiguration configuration)
	{
		var configurationString = configuration.GetConnectionString("Database");

		services.AddScoped<ISaveChangesInterceptor, AuditableEntityInterceptor>();
		services.AddScoped<ISaveChangesInterceptor, DispatchDomainEventsInterceptor>();

		services.AddDbContext<ApplicationDbContext>((sp,options) =>
		{
			options.AddInterceptors(sp.GetServices<ISaveChangesInterceptor>());
			options.UseSqlServer(configurationString);

		});

		// Resolve the SAME scoped ApplicationDbContext instance, so handlers and the
		// MassTransit inbox share one DbContext (and therefore one transaction).
		services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());

		// Simulated payment provider (see SimulatedPaymentGateway for the test rules)
		services.AddScoped<IPaymentGateway, SimulatedPaymentGateway>();

		services.AddMessageBroker(configuration,
								  typeof(IApplicationDbContext).Assembly, // consumers live in Ordering.Application
								  config =>
		{
			// Order saga, stored in the Ordering database next to the orders
			config.AddSagaStateMachine<OrderStateMachine, OrderState>()
				  .EntityFrameworkRepository(repository =>
				  {
					  repository.ExistingDbContext<ApplicationDbContext>();
					  repository.UseSqlServer();
				  });

			// Inbox + outbox tables stored in the Ordering database
			config.AddEntityFrameworkOutbox<ApplicationDbContext>(outbox =>
			{
				outbox.UseSqlServer();
				// How long a processed MessageId is remembered for deduplication
				outbox.DuplicateDetectionWindow = TimeSpan.FromDays(1);
				// Messages published outside a consumer (e.g. from API requests, like
				// "order shipped") are also saved with the database change and sent afterwards
				outbox.UseBusOutbox();
			});

			// Every consumer endpoint runs through the inbox:
			//  - a MessageId that was already consumed is skipped (idempotent consumer)
			//  - the consumer's database changes, the inbox record, and any messages it
			//    publishes are committed in one transaction
			config.AddConfigureEndpointsCallback((context, _, endpoint) =>
			{
				endpoint.UseMessageRetry(retry => retry.Intervals(500, 2000, 5000));
				endpoint.UseEntityFrameworkOutbox<ApplicationDbContext>(context);
			});
		});

		return services;
	}
}
