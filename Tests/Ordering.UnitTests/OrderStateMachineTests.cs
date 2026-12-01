using BuildingBlocks.Messaging.Events;
using MassTransit;
using MassTransit.Testing;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Ordering.Application.Orders.Commands.Lifecycle;
using Ordering.Application.Orders.Saga;

namespace Ordering.UnitTests;

/// <summary>Runs the order saga on MassTransit's in-memory test harness.</summary>
public class OrderStateMachineTests : IAsyncLifetime
{
	private readonly RecordingSender _sender = new();
	private ServiceProvider _provider = default!;
	private ITestHarness _harness = default!;
	private ISagaStateMachineTestHarness<OrderStateMachine, OrderState> _saga = default!;
	private OrderStateMachine Machine => _saga.StateMachine;

	public async Task InitializeAsync()
	{
		_provider = new ServiceCollection()
			.AddSingleton<ISender>(_sender)
			.AddMassTransitTestHarness(x => x.AddSagaStateMachine<OrderStateMachine, OrderState>())
			.BuildServiceProvider(true);
		_harness = _provider.GetRequiredService<ITestHarness>();
		await _harness.Start();
		_saga = _harness.GetSagaStateMachineHarness<OrderStateMachine, OrderState>();
	}

	public async Task DisposeAsync()
	{
		await _harness.Stop();
		await _provider.DisposeAsync();
	}

	private async Task<Guid> Submit(int loyaltyPoints = 0, decimal amount = 100m)
	{
		var orderId = Guid.NewGuid();
		await _harness.Bus.Publish(new OrderSubmittedEvent
		{
			OrderId = orderId,
			CustomerId = Guid.NewGuid(),
			TotalAmount = amount,
			LoyaltyPointsToRedeem = loyaltyPoints,
			Items = [new OrderLineItem { ProductId = Guid.NewGuid(), Quantity = 2, UnitPrice = 50m }]
		});
		Assert.NotNull(await _saga.Exists(orderId, m => m.ReservingStock));
		return orderId;
	}

	private Task<bool> Published<T>(Guid orderId, Func<T, Guid> id) where T : class =>
		_harness.Published.Any<T>(m => id(m.Context.Message) == orderId);

	[Fact]
	public async Task Happy_path_with_points_reaches_delivery_and_finishes()
	{
		var orderId = await Submit(loyaltyPoints: 500);
		Assert.True(await Published<ReserveInventoryCommand>(orderId, m => m.OrderId));

		await _harness.Bus.Publish(new InventoryReservedEvent { OrderId = orderId });
		Assert.NotNull(await _saga.Exists(orderId, m => m.RedeemingPoints));
		Assert.True(await Published<RedeemLoyaltyPointsCommand>(orderId, m => m.OrderId));

		await _harness.Bus.Publish(new LoyaltyPointsRedeemedEvent { OrderId = orderId, Points = 500 });
		Assert.NotNull(await _saga.Exists(orderId, m => m.ProcessingPayment));
		Assert.True(await Published<ProcessPaymentCommand>(orderId, m => m.OrderId));

		await _harness.Bus.Publish(new PaymentSucceededEvent { OrderId = orderId, TransactionId = "PAY-1" });
		Assert.NotNull(await _saga.Exists(orderId, m => m.AwaitingShipment));
		Assert.Contains(_sender.Sent, c => c is MarkOrderPaidCommand p && p.OrderId == orderId && p.TransactionId == "PAY-1");

		await _harness.Bus.Publish(new OrderShippedEvent { OrderId = orderId, Carrier = "DHL", TrackingNumber = "T1" });
		Assert.NotNull(await _saga.Exists(orderId, m => m.Shipped));
		Assert.True(await Published<CommitInventoryCommand>(orderId, m => m.OrderId));

		await _harness.Bus.Publish(new OrderDeliveredEvent { OrderId = orderId, Amount = 100m });
		Assert.True(await _saga.NotExists(orderId) is null); // finalized and removed
	}

	[Fact]
	public async Task Without_points_skips_redemption_and_goes_to_payment()
	{
		var orderId = await Submit(loyaltyPoints: 0);
		await _harness.Bus.Publish(new InventoryReservedEvent { OrderId = orderId });

		Assert.NotNull(await _saga.Exists(orderId, m => m.ProcessingPayment));
		Assert.False(await Published<RedeemLoyaltyPointsCommand>(orderId, m => m.OrderId));
	}

	[Fact]
	public async Task Out_of_stock_cancels_the_order_without_charging()
	{
		var orderId = await Submit();
		await _harness.Bus.Publish(new InventoryReservationFailedEvent { OrderId = orderId, Reason = "Not enough stock" });

		Assert.True(await _saga.NotExists(orderId) is null);
		Assert.Contains(_sender.Sent, c => c is CancelOrderCommand cancel && cancel.OrderId == orderId);
		Assert.False(await Published<ProcessPaymentCommand>(orderId, m => m.OrderId));
	}

	[Fact]
	public async Task Declined_payment_releases_stock_and_returns_points()
	{
		var orderId = await Submit(loyaltyPoints: 200);
		await _harness.Bus.Publish(new InventoryReservedEvent { OrderId = orderId });
		await _harness.Bus.Publish(new LoyaltyPointsRedeemedEvent { OrderId = orderId, Points = 200 });
		Assert.NotNull(await _saga.Exists(orderId, m => m.ProcessingPayment));

		await _harness.Bus.Publish(new PaymentFailedEvent { OrderId = orderId, Reason = "Card declined" });

		Assert.True(await _saga.NotExists(orderId) is null);
		Assert.True(await Published<ReleaseInventoryCommand>(orderId, m => m.OrderId));
		Assert.True(await Published<RefundLoyaltyPointsCommand>(orderId, m => m.OrderId));
		Assert.Contains(_sender.Sent, c => c is CancelOrderCommand cancel && cancel.OrderId == orderId);
	}

	[Fact]
	public async Task Failed_point_redemption_releases_stock()
	{
		var orderId = await Submit(loyaltyPoints: 9999);
		await _harness.Bus.Publish(new InventoryReservedEvent { OrderId = orderId });
		await _harness.Bus.Publish(new LoyaltyPointsRedemptionFailedEvent { OrderId = orderId, Reason = "Not enough points" });

		Assert.True(await _saga.NotExists(orderId) is null);
		Assert.True(await Published<ReleaseInventoryCommand>(orderId, m => m.OrderId));
		Assert.False(await Published<ProcessPaymentCommand>(orderId, m => m.OrderId));
	}

	[Fact]
	public async Task Cancel_before_shipping_refunds_everything()
	{
		var orderId = await PaidOrder(loyaltyPoints: 300);

		await _harness.Bus.Publish(new OrderCancellationRequestedEvent { OrderId = orderId, Reason = "Changed my mind" });

		Assert.True(await _saga.NotExists(orderId) is null);
		Assert.True(await Published<ReleaseInventoryCommand>(orderId, m => m.OrderId));
		Assert.True(await _harness.Published.Any<RefundPaymentCommand>(m =>
			m.Context.Message.OrderId == orderId && m.Context.Message.TransactionId == "PAY-9" && m.Context.Message.Amount == 100m));
		Assert.True(await Published<RefundLoyaltyPointsCommand>(orderId, m => m.OrderId));
	}

	[Fact]
	public async Task Cancel_that_loses_the_race_with_shipping_changes_nothing()
	{
		var orderId = await PaidOrder();
		_sender.CancelResult = false; // the order had already shipped

		await _harness.Bus.Publish(new OrderCancellationRequestedEvent { OrderId = orderId, Reason = "Too late" });
		Assert.True(await _saga.Consumed.Any<OrderCancellationRequestedEvent>(m => m.Context.Message.OrderId == orderId));

		Assert.NotNull(await _saga.Exists(orderId, m => m.AwaitingShipment));
		Assert.False(await Published<RefundPaymentCommand>(orderId, m => m.OrderId));
	}

	[Fact]
	public async Task Unexpected_late_event_is_ignored()
	{
		var orderId = await PaidOrder();

		// e.g. a duplicate "reserved" published again by Inventory after a retry
		await _harness.Bus.Publish(new InventoryReservedEvent { OrderId = orderId });
		Assert.True(await _saga.Consumed.Any<InventoryReservedEvent>(m => m.Context.Message.OrderId == orderId));

		Assert.NotNull(await _saga.Exists(orderId, m => m.AwaitingShipment));
		Assert.False(await _harness.Published.Any<Fault<InventoryReservedEvent>>());
	}

	private async Task<Guid> PaidOrder(int loyaltyPoints = 0)
	{
		var orderId = await Submit(loyaltyPoints);
		await _harness.Bus.Publish(new InventoryReservedEvent { OrderId = orderId });
		if (loyaltyPoints > 0)
		{
			Assert.NotNull(await _saga.Exists(orderId, m => m.RedeemingPoints));
			await _harness.Bus.Publish(new LoyaltyPointsRedeemedEvent { OrderId = orderId, Points = loyaltyPoints });
		}
		Assert.NotNull(await _saga.Exists(orderId, m => m.ProcessingPayment));
		await _harness.Bus.Publish(new PaymentSucceededEvent { OrderId = orderId, TransactionId = "PAY-9" });
		Assert.NotNull(await _saga.Exists(orderId, m => m.AwaitingShipment));
		return orderId;
	}

	/// <summary>Stands in for MediatR: records the commands the saga sends and returns success.</summary>
	private sealed class RecordingSender : ISender
	{
		public List<object> Sent { get; } = new();
		public bool CancelResult { get; set; } = true;

		public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
		{
			lock (Sent) Sent.Add(request);
			object result = request is CancelOrderCommand ? CancelResult : true;
			return Task.FromResult((TResponse)result);
		}

		public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest
		{
			lock (Sent) Sent.Add(request);
			return Task.CompletedTask;
		}

		public Task<object?> Send(object request, CancellationToken cancellationToken = default)
		{
			lock (Sent) Sent.Add(request);
			return Task.FromResult<object?>(true);
		}

		public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
			throw new NotSupportedException();

		public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
			throw new NotSupportedException();
	}
}
