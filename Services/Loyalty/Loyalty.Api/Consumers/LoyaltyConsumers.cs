using BuildingBlocks.Messaging.Events;
using Loyalty.Api.Services;
using MassTransit;

namespace Loyalty.Api.Consumers;

public class RedeemLoyaltyPointsConsumer(LoyaltyService loyalty) : IConsumer<RedeemLoyaltyPointsCommand>
{
	public async Task Consume(ConsumeContext<RedeemLoyaltyPointsCommand> context)
	{
		var message = context.Message;
		var failure = await loyalty.Redeem(message.OrderId, message.CustomerId, message.Points, context.CancellationToken);

		if (failure is null)
			await context.Publish(new LoyaltyPointsRedeemedEvent { OrderId = message.OrderId, Points = message.Points });
		else
			await context.Publish(new LoyaltyPointsRedemptionFailedEvent { OrderId = message.OrderId, Reason = failure });
	}
}

public class RefundLoyaltyPointsConsumer(LoyaltyService loyalty) : IConsumer<RefundLoyaltyPointsCommand>
{
	public Task Consume(ConsumeContext<RefundLoyaltyPointsCommand> context) =>
		loyalty.RefundRedemption(context.Message.OrderId, context.Message.CustomerId, context.CancellationToken);
}

/// <summary>Points are earned when the order is delivered (not when paid), so cancelled orders never earn.</summary>
public class OrderDeliveredConsumer(LoyaltyService loyalty) : IConsumer<OrderDeliveredEvent>
{
	public Task Consume(ConsumeContext<OrderDeliveredEvent> context) =>
		loyalty.EarnForOrder(context.Message.OrderId, context.Message.CustomerId, context.Message.Amount, context.CancellationToken);
}

public class ReturnCompletedConsumer(LoyaltyService loyalty) : IConsumer<ReturnCompletedEvent>
{
	public Task Consume(ConsumeContext<ReturnCompletedEvent> context) =>
		loyalty.ReverseForReturn(context.Message.ReturnId, context.Message.OrderId,
								 context.Message.CustomerId, context.Message.RefundAmount, context.CancellationToken);
}
