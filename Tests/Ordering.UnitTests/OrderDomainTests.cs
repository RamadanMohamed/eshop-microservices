using Ordering.Domain.Enums;
using Ordering.Domain.Events;
using Ordering.Domain.Exceptions;
using Ordering.Domain.Models;
using Ordering.Domain.ValueObjects;

namespace Ordering.UnitTests;

public class OrderDomainTests
{
	private static readonly ProductId Phone = ProductId.Of(Guid.NewGuid());
	private static readonly ProductId Case = ProductId.Of(Guid.NewGuid());

	private static Order NewOrder()
	{
		var address = Address.Of("Ada", "Lovelace", "ada@example.com", "1 Main St", "UK", "London", "12345");
		var order = Order.Create(OrderId.Of(Guid.NewGuid()), CoustomerId.Of(Guid.NewGuid()), OrderName.Of("swn"),
								 address, address, Payment.Of("Ada", "4111111111111111", "12/30", "123", 1));
		order.Add(Phone, 2, 400m); // 800
		order.Add(Case, 1, 200m);  // 200 → subtotal 1000
		return order;
	}

	private static Order DeliveredOrder()
	{
		var order = NewOrder();
		order.MarkPaid("PAY-1");
		order.Ship("DHL", "T-1");
		order.Deliver();
		return order;
	}

	[Fact]
	public void Total_subtracts_coupon_and_points()
	{
		var order = NewOrder();
		order.ApplyDiscounts("SAVE50", 50m, 1_000); // $50 + 1000 points ($10)

		Assert.Equal(1000m, order.SubTotal);
		Assert.Equal(10m, order.LoyaltyDiscount);
		Assert.Equal(940m, order.TotalPrice);
	}

	[Fact]
	public void Points_are_capped_at_what_is_left_to_pay()
	{
		var order = NewOrder();
		order.ApplyDiscounts(null, 0, 1_000_000);

		Assert.Equal(100_000, order.LoyaltyPointsRedeemed); // $1000 worth
		Assert.Equal(0m, order.TotalPrice);
	}

	[Fact]
	public void Total_adds_shipping_and_tax_before_points()
	{
		var order = NewOrder();                       // items 1000
		order.ApplyCharges("STANDARD", 10m, 0.05m, 45m); // tax on 900 after coupon
		order.ApplyDiscounts("SAVE100", 100m, 5_000);   // $50 of points

		Assert.Equal(955m, order.AmountBeforePoints);    // 1000 - 100 + 10 + 45
		Assert.Equal(905m, order.TotalPrice);
	}

	[Fact]
	public void Return_refund_excludes_shipping()
	{
		var order = NewOrder();                         // items 1000
		order.ApplyCharges("EXPRESS", 20m, 0.10m, 100m);  // paid 1120
		order.MarkPaid("PAY-1");
		order.Ship("DHL", "T-1");
		order.Deliver();

		var request = ReturnRequest.Create(order,
			new Dictionary<ProductId, int> { [Case] = 1 }, new Dictionary<ProductId, int>(), "Wrong size");

		Assert.Equal(220m, request.RefundAmount); // 200 item + 10% tax, no shipping
	}

	[Fact]
	public void Lifecycle_moves_through_paid_shipped_delivered()
	{
		var order = DeliveredOrder();

		Assert.Equal(OrderStatus.Completed, order.Status);
		Assert.Equal("PAY-1", order.PaymentTransactionId);
		Assert.Equal("T-1", order.TrackingNumber);
		Assert.NotNull(order.DeliveredAt);
		Assert.Contains(order.DomainEvents, e => e is OrderDeliveredDomainEvent);
	}

	[Fact]
	public void Cannot_ship_an_unpaid_order()
	{
		var order = NewOrder();
		Assert.Throws<DomainException>(() => order.Ship("DHL", "T-1"));
	}

	[Fact]
	public void Cannot_cancel_after_shipping()
	{
		var order = NewOrder();
		order.MarkPaid("PAY-1");
		order.Ship("DHL", "T-1");

		Assert.Throws<DomainException>(() => order.EnsureCanBeCancelled());
		Assert.Throws<DomainException>(() => order.Cancel("too late"));
	}

	[Fact]
	public void Cancelling_a_paid_order_reports_it_was_paid()
	{
		var order = NewOrder();
		order.MarkPaid("PAY-1");
		order.Cancel("Changed my mind");

		Assert.Equal(OrderStatus.Cancelled, order.Status);
		Assert.Contains(order.DomainEvents, e => e is OrderCancelledDomainEvent { WasPaid: true });
	}

	[Fact]
	public void Return_refund_matches_what_was_paid_after_discounts()
	{
		var order = NewOrder();
		order.ApplyDiscounts("WELCOME10", 100m, 0); // paid 900 of 1000 → 90%
		order.MarkPaid("PAY-1");
		order.Ship("DHL", "T-1");
		order.Deliver();

		var request = ReturnRequest.Create(order,
			new Dictionary<ProductId, int> { [Phone] = 1 },
			new Dictionary<ProductId, int>(),
			"Broken screen");

		Assert.Equal(360m, request.RefundAmount); // 400 × 0.9
		Assert.Equal(ReturnStatus.Requested, request.Status);
	}

	[Fact]
	public void Cannot_return_more_than_was_ordered_minus_earlier_returns()
	{
		var order = DeliveredOrder();

		Assert.Throws<DomainException>(() => ReturnRequest.Create(order,
			new Dictionary<ProductId, int> { [Phone] = 2 },
			new Dictionary<ProductId, int> { [Phone] = 1 }, // one phone already returned
			"Both broken"));
	}

	[Fact]
	public void Cannot_return_an_order_that_was_not_delivered()
	{
		var order = NewOrder();
		order.MarkPaid("PAY-1");
		Assert.Throws<DomainException>(() => order.EnsureCanBeReturned(DateTime.UtcNow, TimeSpan.FromDays(30)));
	}

	[Fact]
	public void Return_window_closes_after_30_days()
	{
		var order = DeliveredOrder();
		Assert.Throws<DomainException>(() => order.EnsureCanBeReturned(DateTime.UtcNow.AddDays(31), TimeSpan.FromDays(30)));
	}

	[Fact]
	public void Completing_an_approved_return_raises_the_event()
	{
		var order = DeliveredOrder();
		var request = ReturnRequest.Create(order,
			new Dictionary<ProductId, int> { [Case] = 1 }, new Dictionary<ProductId, int>(), "Wrong colour");

		Assert.Throws<DomainException>(() => request.Complete("REF-1")); // not approved yet
		request.Approve();
		request.Complete("REF-1");

		Assert.Equal(ReturnStatus.Completed, request.Status);
		Assert.Contains(request.DomainEvents, e => e is ReturnCompletedDomainEvent);
	}
}
