using BuildingBlocks.Messaging.Events;
using MassTransit;

namespace Inventory.Api.Consumers;

/// <summary>
/// Every new catalog product gets a stock record so staff can receive stock for it. Imported products arrive
/// with the supplier's stock level, recorded as a "Received" movement.
/// </summary>
public class ProductCreatedConsumer(IDocumentSession session, ILogger<ProductCreatedConsumer> logger)
	: IConsumer<ProductCreatedEvent>
{
	public async Task Consume(ConsumeContext<ProductCreatedEvent> context)
	{
		var message = context.Message;
		if (await session.LoadAsync<InventoryItem>(message.ProductId, context.CancellationToken) is not null)
			return; // already exists (duplicate message or created by hand)

		var initial = Math.Max(0, message.InitialStock);
		session.Insert(new InventoryItem { Id = message.ProductId, ProductName = message.Name, OnHand = initial, ReorderLevel = 5 });
		if (initial > 0)
		{
			session.Store(new StockMovement
			{
				ProductId = message.ProductId,
				Type = StockMovementType.Received,
				Quantity = initial,
				Reason = "Initial stock from product import"
			});
		}
		await session.SaveChangesAsync(context.CancellationToken);
		logger.LogInformation("Stock record opened for new product {ProductId} ({Name}) with {OnHand} on hand",
			message.ProductId, message.Name, initial);
	}
}

public class ProductUpdatedConsumer(IDocumentSession session) : IConsumer<ProductUpdatedEvent>
{
	public async Task Consume(ConsumeContext<ProductUpdatedEvent> context)
	{
		var item = await session.LoadAsync<InventoryItem>(context.Message.ProductId, context.CancellationToken);
		if (item is null || item.ProductName == context.Message.Name)
			return;

		item.ProductName = context.Message.Name;
		item.UpdatedAt = DateTime.UtcNow;
		session.Store(item);
		await session.SaveChangesAsync(context.CancellationToken);
	}
}

/// <summary>A deleted product's empty stock record goes too; one with stock or reservations is kept for staff to resolve.</summary>
public class ProductDeletedConsumer(IDocumentSession session, ILogger<ProductDeletedConsumer> logger)
	: IConsumer<ProductDeletedEvent>
{
	public async Task Consume(ConsumeContext<ProductDeletedEvent> context)
	{
		var item = await session.LoadAsync<InventoryItem>(context.Message.ProductId, context.CancellationToken);
		if (item is null)
			return;

		if (item.OnHand > 0 || item.Reserved > 0)
		{
			logger.LogWarning("Product {ProductId} was deleted but still has {OnHand} on hand / {Reserved} reserved",
				item.Id, item.OnHand, item.Reserved);
			return;
		}

		session.Delete(item);
		await session.SaveChangesAsync(context.CancellationToken);
	}
}
