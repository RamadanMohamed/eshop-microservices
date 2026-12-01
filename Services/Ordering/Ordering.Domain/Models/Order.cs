
using Ordering.Domain.Events;
using Ordering.Domain.Exceptions;

namespace Ordering.Domain.Models;

public class Order : Aggregate<OrderId>
{
	public const decimal LoyaltyPointValue = 0.01m; // 1 point = $0.01

	private readonly List<OrderItem> _orderItems = new();
	public IReadOnlyList<OrderItem> OrderItems => _orderItems.AsReadOnly();
	public CoustomerId CoustomerId { get; private set; } = default!;
	public OrderName OrderName { get; private set; } = default!;
    public Address ShippingAddress { get; set; } = default!;
	public Address BillingAddress { get; set; } = default!;
	public Payment Payment { get; set; } = default!;
	public OrderStatus Status { get; set; } = OrderStatus.Pending;

	// Discounts
	public string? CouponCode { get; private set; }
	public decimal CouponDiscount { get; private set; }
	public int LoyaltyPointsRedeemed { get; private set; }
	public decimal LoyaltyDiscount { get; private set; }

	// Shipping and tax (quoted at checkout)
	public string? ShippingMethod { get; private set; }
	public decimal ShippingCost { get; private set; }
	public decimal TaxRate { get; private set; }
	public decimal TaxAmount { get; private set; }

	// Payment and fulfilment
	public string? PaymentTransactionId { get; private set; }
	public DateTime? PaidAt { get; private set; }
	public string? Carrier { get; private set; }
	public string? TrackingNumber { get; private set; }
	public DateTime? ShippedAt { get; private set; }
	public DateTime? DeliveredAt { get; private set; }
	public DateTime? CancelledAt { get; private set; }
	public string? CancellationReason { get; private set; }

	/// <summary>Items total (unit prices already include per-product discounts).</summary>
	public decimal SubTotal => OrderItems.Sum(x => x.Price * x.Quantity);

	/// <summary>Amount charged: items − coupon + shipping + tax − loyalty points.</summary>
    public decimal TotalPrice
	{
		get => Math.Max(0, AmountBeforePoints - LoyaltyDiscount); private set { }
	}

	/// <summary>What the customer owes before spending loyalty points.</summary>
	public decimal AmountBeforePoints => Math.Max(0, SubTotal - CouponDiscount) + ShippingCost + TaxAmount;

	/// <summary>Customer contact (from the shipping address) for notifications.</summary>
	public string CustomerEmail => ShippingAddress?.EmailAddress ?? string.Empty;
	public string CustomerName => ShippingAddress is null ? string.Empty : $"{ShippingAddress.FirstName} {ShippingAddress.LastName}".Trim();

	/// <summary>Set shipping and tax quoted at checkout. Call after adding items, before ApplyDiscounts.</summary>
	public void ApplyCharges(string? shippingMethod, decimal shippingCost, decimal taxRate, decimal taxAmount)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(shippingCost);
		ArgumentOutOfRangeException.ThrowIfNegative(taxRate);
		ArgumentOutOfRangeException.ThrowIfNegative(taxAmount);
		ShippingMethod = shippingMethod;
		ShippingCost = shippingCost;
		TaxRate = taxRate;
		TaxAmount = taxAmount;
	}

	public static Order Create(OrderId id,
							   CoustomerId customerId,
							   OrderName orderName,
							   Address shippingAddress,
							   Address billingAddress,
							   Payment payment)
	{
		var order = new Order
		{
			Id = id,
			CoustomerId = customerId,
			OrderName = orderName,
			ShippingAddress = shippingAddress,
			BillingAddress = billingAddress,
			Payment = payment,
			Status = OrderStatus.Pending
		};
		order.AddDomainEvent(new OrderCreatedEvent(order));
		return order;
	}

	public void Update(OrderName orderName,
					   Address shippingAddress,
					   Address billingAddress,
					   Payment payment,
					   OrderStatus status)
	{
		OrderName = orderName;
		ShippingAddress = shippingAddress;
		BillingAddress = billingAddress;
		Payment = payment;
		Status = status;
		AddDomainEvent(new OrderUpdatedEvent(this));
	}

	public void Add(ProductId productId, int quantity, decimal price)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(price);
		var orderItem = new OrderItem(Id, productId, quantity, price);
		_orderItems.Add(orderItem);
	}

	public void Remove(ProductId productId)
	{
		var orderItem = _orderItems.FirstOrDefault(x => x.ProductId == productId);
		if (orderItem != null)
		{
			_orderItems.Remove(orderItem);
		}
	}

	/// <summary>Apply checkout discounts. Call after the items are added.</summary>
	public void ApplyDiscounts(string? couponCode, decimal couponDiscount, int loyaltyPointsToRedeem)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(couponDiscount);
		ArgumentOutOfRangeException.ThrowIfNegative(loyaltyPointsToRedeem);

		CouponCode = string.IsNullOrWhiteSpace(couponCode) ? null : couponCode;
		CouponDiscount = CouponCode is null ? 0 : Math.Min(couponDiscount, SubTotal);

		// Never let points pay for more than what's left to pay
		var remaining = AmountBeforePoints;
		var maxPoints = (int)Math.Floor(remaining / LoyaltyPointValue);
		LoyaltyPointsRedeemed = Math.Min(loyaltyPointsToRedeem, maxPoints);
		LoyaltyDiscount = LoyaltyPointsRedeemed * LoyaltyPointValue;
	}

	public void MarkPaid(string transactionId)
	{
		if (Status == OrderStatus.Paid && PaymentTransactionId == transactionId)
			return; // already applied
		EnsureStatus("mark as paid", OrderStatus.Pending);

		Status = OrderStatus.Paid;
		PaymentTransactionId = transactionId;
		PaidAt = DateTime.UtcNow;
		AddDomainEvent(new OrderPaidDomainEvent(this));
	}

	public void Ship(string carrier, string trackingNumber)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(carrier);
		ArgumentException.ThrowIfNullOrWhiteSpace(trackingNumber);
		EnsureStatus("ship", OrderStatus.Paid);

		Status = OrderStatus.Shipped;
		Carrier = carrier;
		TrackingNumber = trackingNumber;
		ShippedAt = DateTime.UtcNow;
		AddDomainEvent(new OrderShippedDomainEvent(this));
	}

	public void Deliver()
	{
		EnsureStatus("mark as delivered", OrderStatus.Shipped);

		Status = OrderStatus.Completed;
		DeliveredAt = DateTime.UtcNow;
		AddDomainEvent(new OrderDeliveredDomainEvent(this));
	}

	/// <summary>A cancellation can only be requested once paid and before shipping.</summary>
	public void EnsureCanBeCancelled()
	{
		if (Status == OrderStatus.Pending)
			throw new DomainException("The order is still being processed; try again in a moment.");
		EnsureStatus("cancel", OrderStatus.Paid);
	}

	public void Cancel(string reason)
	{
		if (Status == OrderStatus.Cancelled)
			return; // already applied
		EnsureStatus("cancel", OrderStatus.Pending, OrderStatus.Paid);

		var wasPaid = Status == OrderStatus.Paid;
		Status = OrderStatus.Cancelled;
		CancellationReason = reason;
		CancelledAt = DateTime.UtcNow;
		AddDomainEvent(new OrderCancelledDomainEvent(this, wasPaid));
	}

	public void EnsureCanBeReturned(DateTime nowUtc, TimeSpan returnWindow)
	{
		EnsureStatus("return", OrderStatus.Completed, OrderStatus.PartiallyReturned);
		if (DeliveredAt is not null && nowUtc > DeliveredAt.Value + returnWindow)
			throw new DomainException($"The {returnWindow.TotalDays:0}-day return window for this order has closed.");
	}

	public void MarkReturned(bool fullyReturned)
	{
		EnsureStatus("mark as returned", OrderStatus.Completed, OrderStatus.PartiallyReturned);
		Status = fullyReturned ? OrderStatus.Returned : OrderStatus.PartiallyReturned;
	}

	/// <summary>
	/// Refund per $1 of item price: what was paid for the goods (after coupon and points,
	/// including their tax) divided by the item total. Shipping is not refunded.
	/// </summary>
	public decimal PaidRatio => SubTotal == 0 ? 0 : Math.Max(0, TotalPrice - ShippingCost) / SubTotal;

	private void EnsureStatus(string action, params OrderStatus[] allowed)
	{
		if (!allowed.Contains(Status))
			throw new DomainException($"Can't {action} an order that is {Status}.");
	}
}
