using BuildingBlocks.Messaging.Events;
using Inventory.Api.Services;
using MassTransit;

namespace Inventory.Api.Consumers;

public class ReserveInventoryConsumer(StockService stock) : IConsumer<ReserveInventoryCommand>
{
	public async Task Consume(ConsumeContext<ReserveInventoryCommand> context)
	{
		var message = context.Message;
		var outcome = await stock.Reserve(message.OrderId, message.Items, context.CancellationToken);
		if (outcome is null)
			return;

		// Published after the reservation is saved. If publishing fails the message is
		// retried, finds the saved reservation, and publishes the same outcome again.
		if (outcome.Succeeded)
			await context.Publish(new InventoryReservedEvent { OrderId = message.OrderId });
		else
			await context.Publish(new InventoryReservationFailedEvent
			{
				OrderId = message.OrderId,
				Reason = outcome.FailureReason ?? "Stock reservation failed."
			});
	}
}

public class ReleaseInventoryConsumer(StockService stock) : IConsumer<ReleaseInventoryCommand>
{
	public Task Consume(ConsumeContext<ReleaseInventoryCommand> context) =>
		stock.Release(context.Message.OrderId, context.CancellationToken);
}

public class CommitInventoryConsumer(StockService stock) : IConsumer<CommitInventoryCommand>
{
	public Task Consume(ConsumeContext<CommitInventoryCommand> context) =>
		stock.Commit(context.Message.OrderId, context.CancellationToken);
}

public class ReturnCompletedConsumer(StockService stock) : IConsumer<ReturnCompletedEvent>
{
	public Task Consume(ConsumeContext<ReturnCompletedEvent> context) =>
		stock.Restock(context.Message.ReturnId, context.Message.OrderId, context.Message.Items, context.CancellationToken);
}
