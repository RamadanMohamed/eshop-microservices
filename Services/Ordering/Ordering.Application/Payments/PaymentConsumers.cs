using BuildingBlocks.Messaging.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Ordering.Application.Data;
using Ordering.Domain.ValueObjects;

namespace Ordering.Application.Payments;

/// <summary>
/// Payment step of the order saga. It runs in Ordering for now (it needs the card
/// details stored on the order); because it only talks through messages it can move
/// to its own Payment service later without changing the saga.
/// </summary>
public class ProcessPaymentConsumer(IApplicationDbContext db,
									IPaymentGateway gateway,
									ILogger<ProcessPaymentConsumer> logger) : IConsumer<ProcessPaymentCommand>
{
	public async Task Consume(ConsumeContext<ProcessPaymentCommand> context)
	{
		var message = context.Message;
		var orderId = OrderId.Of(message.OrderId);
		var order = await db.Orders.AsNoTracking()
			.FirstOrDefaultAsync(o => o.Id == orderId, context.CancellationToken);
		if (order is null)
		{
			await context.Publish(new PaymentFailedEvent { OrderId = message.OrderId, Reason = "Order not found." });
			return;
		}

		var result = message.Amount <= 0
			? PaymentResult.Success("NO-CHARGE") // fully covered by coupon/points
			: await gateway.ChargeAsync(message.OrderId, message.Amount, order.Payment.CartNumber, context.CancellationToken);

		if (result.Succeeded)
		{
			logger.LogInformation("Payment {TransactionId} taken for order {OrderId}: {Amount}",
								  result.TransactionId, message.OrderId, message.Amount);
			await context.Publish(new PaymentSucceededEvent { OrderId = message.OrderId, TransactionId = result.TransactionId! });
		}
		else
		{
			logger.LogWarning("Payment declined for order {OrderId}: {Reason}", message.OrderId, result.FailureReason);
			await context.Publish(new PaymentFailedEvent { OrderId = message.OrderId, Reason = result.FailureReason ?? "Payment declined." });
		}
	}
}

public class RefundPaymentConsumer(IPaymentGateway gateway, ILogger<RefundPaymentConsumer> logger)
	: IConsumer<RefundPaymentCommand>
{
	public async Task Consume(ConsumeContext<RefundPaymentCommand> context)
	{
		var message = context.Message;
		if (message.Amount <= 0 || message.TransactionId == "NO-CHARGE")
			return;

		var result = await gateway.RefundAsync(message.TransactionId, message.Amount, context.CancellationToken);
		if (!result.Succeeded)
			// Throwing lets MassTransit retry, then park the message in the error queue for follow-up
			throw new InvalidOperationException($"Refund for order {message.OrderId} failed: {result.FailureReason}");

		logger.LogInformation("Refund {RefundId} issued for order {OrderId}: {Amount}",
							  result.TransactionId, message.OrderId, message.Amount);
	}
}
