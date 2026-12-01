using Ordering.Domain.Events;
using Ordering.Domain.Exceptions;

namespace Ordering.Domain.Models;

public enum ReturnStatus
{
	Requested = 1,   // customer asked to return items
	Approved = 2,    // customer may send the items back
	Rejected = 3,
	Completed = 4    // items received, restocked and refunded
}

/// <summary>A customer's request to return some or all items of a delivered order.</summary>
public class ReturnRequest : Aggregate<Guid>
{
	private readonly List<ReturnItem> _items = new();
	public IReadOnlyList<ReturnItem> Items => _items.AsReadOnly();

	public OrderId OrderId { get; private set; } = default!;
	public CoustomerId CustomerId { get; private set; } = default!;
	public string CustomerEmail { get; private set; } = string.Empty;
	public string CustomerName { get; private set; } = string.Empty;
	public string Reason { get; private set; } = string.Empty;
	public ReturnStatus Status { get; private set; }
	public decimal RefundAmount { get; private set; }
	public string? RefundTransactionId { get; private set; }
	public string? RejectionReason { get; private set; }
	public DateTime RequestedAt { get; private set; }
	public DateTime? ApprovedAt { get; private set; }
	public DateTime? CompletedAt { get; private set; }

	private ReturnRequest() { }

	/// <param name="alreadyReturned">Quantities per product in earlier, non-rejected returns.</param>
	public static ReturnRequest Create(Order order,
									   IReadOnlyDictionary<ProductId, int> requested,
									   IReadOnlyDictionary<ProductId, int> alreadyReturned,
									   string reason)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(reason);
		if (requested.Count == 0 || requested.Values.Any(q => q <= 0))
			throw new DomainException("Choose at least one item, with a quantity above zero.");

		var request = new ReturnRequest
		{
			Id = Guid.NewGuid(),
			OrderId = order.Id,
			CustomerId = order.CoustomerId,
			CustomerEmail = order.CustomerEmail,
			CustomerName = order.CustomerName,
			Reason = reason,
			Status = ReturnStatus.Requested,
			RequestedAt = DateTime.UtcNow
		};

		foreach (var (productId, quantity) in requested)
		{
			var ordered = order.OrderItems.Where(i => i.ProductId == productId).ToList();
			if (ordered.Count == 0)
				throw new DomainException($"Product {productId.Value} is not part of this order.");

			var orderedQuantity = ordered.Sum(i => i.Quantity);
			var returnable = orderedQuantity - alreadyReturned.GetValueOrDefault(productId);
			if (quantity > returnable)
				throw new DomainException($"Only {returnable} unit(s) of product {productId.Value} can still be returned.");

			// Refund what the customer actually paid per unit (after coupon/points)
			var unitRefund = Math.Round(ordered[0].Price * order.PaidRatio, 2, MidpointRounding.AwayFromZero);
			request._items.Add(new ReturnItem(request.Id, productId, quantity, unitRefund));
		}

		request.RefundAmount = request._items.Sum(i => i.UnitRefund * i.Quantity);
		request.AddDomainEvent(new ReturnStatusChangedDomainEvent(request));
		return request;
	}

	public void Approve()
	{
		EnsureStatus("approve", ReturnStatus.Requested);
		Status = ReturnStatus.Approved;
		ApprovedAt = DateTime.UtcNow;
		AddDomainEvent(new ReturnStatusChangedDomainEvent(this));
	}

	public void Reject(string reason)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(reason);
		EnsureStatus("reject", ReturnStatus.Requested, ReturnStatus.Approved);
		Status = ReturnStatus.Rejected;
		RejectionReason = reason;
		AddDomainEvent(new ReturnStatusChangedDomainEvent(this));
	}

	/// <summary>Goods received and refund issued.</summary>
	public void Complete(string refundTransactionId)
	{
		EnsureStatus("complete", ReturnStatus.Approved);
		Status = ReturnStatus.Completed;
		RefundTransactionId = refundTransactionId;
		CompletedAt = DateTime.UtcNow;
		AddDomainEvent(new ReturnCompletedDomainEvent(this));
	}

	private void EnsureStatus(string action, params ReturnStatus[] allowed)
	{
		if (!allowed.Contains(Status))
			throw new DomainException($"Can't {action} a return that is {Status}.");
	}
}

public class ReturnItem
{
	internal ReturnItem(Guid returnRequestId, ProductId productId, int quantity, decimal unitRefund)
	{
		Id = Guid.NewGuid();
		ReturnRequestId = returnRequestId;
		ProductId = productId;
		Quantity = quantity;
		UnitRefund = unitRefund;
	}

	private ReturnItem() { }

	public Guid Id { get; private set; }
	public Guid ReturnRequestId { get; private set; }
	public ProductId ProductId { get; private set; } = default!;
	public int Quantity { get; private set; }
	public decimal UnitRefund { get; private set; }
}
