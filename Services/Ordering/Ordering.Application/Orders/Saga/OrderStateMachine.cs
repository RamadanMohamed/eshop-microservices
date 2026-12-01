using BuildingBlocks.Messaging.Events;
using MassTransit;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Ordering.Application.Orders.Commands.Lifecycle;

namespace Ordering.Application.Orders.Saga;

/// <summary>
/// Drives an order from submission to delivery and undoes earlier steps when a later one fails.
///
///   Submitted ──► ReservingStock ──► RedeemingPoints* ──► ProcessingPayment ──► AwaitingShipment ──► Shipped ──► (done)
///                      │ no stock          │ not enough          │ declined              │ cancel requested
///                      ▼                   ▼                     ▼                       ▼
///                  cancelled       release stock,         release stock,        release stock, refund,
///                                    cancelled         return points, cancelled  return points, cancelled
///
///   * only when the customer chose to spend loyalty points.
///
/// Each step is a message to another service (Inventory, Loyalty) or to the payment consumer.
/// The saga row, the order change and the outgoing messages commit in one transaction
/// (EF Core outbox), and the inbox drops duplicate messages.
/// </summary>
public class OrderStateMachine : MassTransitStateMachine<OrderState>
{
	public State ReservingStock { get; private set; } = null!;
	public State RedeemingPoints { get; private set; } = null!;
	public State ProcessingPayment { get; private set; } = null!;
	public State AwaitingShipment { get; private set; } = null!;
	public State Shipped { get; private set; } = null!;

	public Event<OrderSubmittedEvent> OrderSubmitted { get; private set; } = null!;
	public Event<InventoryReservedEvent> InventoryReserved { get; private set; } = null!;
	public Event<InventoryReservationFailedEvent> InventoryReservationFailed { get; private set; } = null!;
	public Event<LoyaltyPointsRedeemedEvent> PointsRedeemed { get; private set; } = null!;
	public Event<LoyaltyPointsRedemptionFailedEvent> PointsRedemptionFailed { get; private set; } = null!;
	public Event<PaymentSucceededEvent> PaymentSucceeded { get; private set; } = null!;
	public Event<PaymentFailedEvent> PaymentFailed { get; private set; } = null!;
	public Event<OrderCancellationRequestedEvent> CancellationRequested { get; private set; } = null!;
	public Event<OrderShippedEvent> OrderShipped { get; private set; } = null!;
	public Event<OrderDeliveredEvent> OrderDelivered { get; private set; } = null!;

	public OrderStateMachine()
	{
		InstanceState(x => x.CurrentState);

		Event(() => OrderSubmitted, x => x.CorrelateById(m => m.Message.OrderId));
		Event(() => InventoryReserved, x => Correlate(x, m => m.OrderId));
		Event(() => InventoryReservationFailed, x => Correlate(x, m => m.OrderId));
		Event(() => PointsRedeemed, x => Correlate(x, m => m.OrderId));
		Event(() => PointsRedemptionFailed, x => Correlate(x, m => m.OrderId));
		Event(() => PaymentSucceeded, x => Correlate(x, m => m.OrderId));
		Event(() => PaymentFailed, x => Correlate(x, m => m.OrderId));
		Event(() => CancellationRequested, x => Correlate(x, m => m.OrderId));
		Event(() => OrderShipped, x => Correlate(x, m => m.OrderId));
		Event(() => OrderDelivered, x => Correlate(x, m => m.OrderId));

		Initially(
			When(OrderSubmitted)
				.Then(ctx =>
				{
					ctx.Saga.CustomerId = ctx.Message.CustomerId;
					ctx.Saga.Amount = ctx.Message.TotalAmount;
					ctx.Saga.LoyaltyPoints = ctx.Message.LoyaltyPointsToRedeem;
					ctx.Saga.CreatedAt = ctx.Saga.UpdatedAt = DateTime.UtcNow;
				})
				.Publish(ctx => new ReserveInventoryCommand { OrderId = ctx.Saga.CorrelationId, Items = ctx.Message.Items })
				.TransitionTo(ReservingStock));

		During(ReservingStock,
			When(InventoryReserved)
				.Then(Touch)
				.IfElse(ctx => ctx.Saga.LoyaltyPoints > 0,
					redeem => redeem
						.Publish(ctx => new RedeemLoyaltyPointsCommand
						{
							OrderId = ctx.Saga.CorrelationId,
							CustomerId = ctx.Saga.CustomerId,
							Points = ctx.Saga.LoyaltyPoints
						})
						.TransitionTo(RedeemingPoints),
					pay => pay
						.Publish(ctx => TakePayment(ctx.Saga))
						.TransitionTo(ProcessingPayment)),

			When(InventoryReservationFailed)
				.Then(ctx => ctx.Saga.FailureReason = ctx.Message.Reason)
				.ThenAsync(ctx => CancelOrder(ctx, $"Out of stock: {ctx.Message.Reason}"))
				.Finalize());

		During(RedeemingPoints,
			When(PointsRedeemed)
				.Then(ctx => { ctx.Saga.PointsRedeemed = true; Touch(ctx); })
				.Publish(ctx => TakePayment(ctx.Saga))
				.TransitionTo(ProcessingPayment),

			When(PointsRedemptionFailed)
				.Then(ctx => ctx.Saga.FailureReason = ctx.Message.Reason)
				.Publish(ctx => new ReleaseInventoryCommand { OrderId = ctx.Saga.CorrelationId })
				.ThenAsync(ctx => CancelOrder(ctx, ctx.Message.Reason))
				.Finalize());

		During(ProcessingPayment,
			When(PaymentSucceeded)
				.Then(ctx => { ctx.Saga.PaymentTransactionId = ctx.Message.TransactionId; Touch(ctx); })
				.ThenAsync(ctx => Send(ctx, new MarkOrderPaidCommand(ctx.Saga.CorrelationId, ctx.Message.TransactionId)))
				.TransitionTo(AwaitingShipment),

			When(PaymentFailed)
				.Then(ctx => ctx.Saga.FailureReason = ctx.Message.Reason)
				.Publish(ctx => new ReleaseInventoryCommand { OrderId = ctx.Saga.CorrelationId })
				.If(ctx => ctx.Saga.PointsRedeemed, refund => refund.Publish(ctx => ReturnPoints(ctx.Saga)))
				.ThenAsync(ctx => CancelOrder(ctx, $"Payment failed: {ctx.Message.Reason}"))
				.Finalize());

		During(AwaitingShipment,
			When(CancellationRequested)
				.ThenAsync(async ctx => ctx.Saga.CancellationAccepted =
					await Send(ctx, new CancelOrderCommand(ctx.Saga.CorrelationId, ctx.Message.Reason)))
				.If(ctx => ctx.Saga.CancellationAccepted, cancelled => cancelled
					.Publish(ctx => new ReleaseInventoryCommand { OrderId = ctx.Saga.CorrelationId })
					.Publish(ctx => new RefundPaymentCommand
					{
						OrderId = ctx.Saga.CorrelationId,
						TransactionId = ctx.Saga.PaymentTransactionId ?? string.Empty,
						Amount = ctx.Saga.Amount
					})
					.If(ctx => ctx.Saga.PointsRedeemed, refund => refund.Publish(ctx => ReturnPoints(ctx.Saga)))
					.Finalize()),

			When(OrderShipped)
				.Then(Touch)
				.Publish(ctx => new CommitInventoryCommand { OrderId = ctx.Saga.CorrelationId })
				.TransitionTo(Shipped));

		During(Shipped,
			When(OrderDelivered)
				.Finalize());

		// Delete the saga row once the order is finished; the order keeps its history
		SetCompletedWhenFinalized();

		// Late or repeated messages (e.g. a cancel request after shipping) are ignored, not failed
		OnUnhandledEvent(ctx => ctx.Ignore());
	}

	private static void Correlate<T>(IEventCorrelationConfigurator<OrderState, T> x, Func<T, Guid> orderId)
		where T : class
	{
		x.CorrelateById(m => orderId(m.Message));
		// Orders created before the saga existed have no instance: drop their events
		x.OnMissingInstance(m => m.Discard());
	}

	private static void Touch<T>(BehaviorContext<OrderState, T> ctx) where T : class =>
		ctx.Saga.UpdatedAt = DateTime.UtcNow;

	private static ProcessPaymentCommand TakePayment(OrderState saga) => new()
	{
		OrderId = saga.CorrelationId,
		CustomerId = saga.CustomerId,
		Amount = saga.Amount
	};

	private static RefundLoyaltyPointsCommand ReturnPoints(OrderState saga) => new()
	{
		OrderId = saga.CorrelationId,
		CustomerId = saga.CustomerId,
		Points = saga.LoyaltyPoints
	};

	private static Task CancelOrder<T>(BehaviorContext<OrderState, T> ctx, string reason) where T : class =>
		Send(ctx, new CancelOrderCommand(ctx.Saga.CorrelationId, reason));

	/// <summary>
	/// Runs a MediatR command in the consumer's DI scope, so it shares the saga's DbContext
	/// and its changes commit in the same transaction as the saga.
	/// </summary>
	private static Task<TResult> Send<T, TResult>(BehaviorContext<OrderState, T> ctx, IRequest<TResult> command)
		where T : class =>
		ctx.GetServiceOrCreateInstance<ISender>().Send(command, ctx.CancellationToken);
}
