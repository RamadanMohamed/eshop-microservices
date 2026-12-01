using BuildingBlocks.Messaging.Events;
using Catalog.Api.Models;
using Marten;
using MassTransit;

namespace Catalog.Api.Consumers;

/// <summary>Keeps the product's star rating in step with the Review service (idempotent: it sets, not adds).</summary>
public class ProductRatingChangedConsumer(IDocumentSession session) : IConsumer<ProductRatingChangedEvent>
{
	public async Task Consume(ConsumeContext<ProductRatingChangedEvent> context)
	{
		var message = context.Message;
		var product = await session.LoadAsync<Product>(message.ProductId, context.CancellationToken);
		if (product is null)
			return;

		product.AverageRating = Math.Round(message.AverageRating, 2);
		product.ReviewCount = message.ReviewCount;
		session.Update(product);
		await session.SaveChangesAsync(context.CancellationToken);
	}
}
