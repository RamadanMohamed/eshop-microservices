using BuildingBlocks.Messaging.Events;
using Marten;
using Microsoft.Extensions.DependencyInjection;

namespace BuildingBlocks.Marten.Outbox;

public static class MartenOutboxExtensions
{
	/// <summary>Registers the outbox document. Call inside AddMarten(options => ...).</summary>
	public static StoreOptions UseOutbox(this StoreOptions options)
	{
		options.Schema.For<OutboxMessage>().Index(m => m.ProcessedOn);
		return options;
	}

	/// <summary>Starts the background publisher for outbox messages.</summary>
	public static IServiceCollection AddMartenOutboxPublisher(this IServiceCollection services) =>
		services.AddHostedService<OutboxProcessor>();

	/// <summary>
	/// Queue an integration event in the current session. It is saved by the next
	/// SaveChangesAsync together with the other changes, then published in the background.
	/// </summary>
	public static void PublishToOutbox(this IDocumentSession session, IntegrationEvent integrationEvent) =>
		session.Store(OutboxMessage.From(integrationEvent));
}
