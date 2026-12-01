using BuildingBlocks.Messaging.Events;
using MassTransit;
using MediatR;
using Ordering.Domain.Events;
using Ordering.Domain.Models;

namespace Ordering.Application.Orders.EventHandlers.Domain;

// Domain events → integration events for other services.
// These run inside SaveChanges, so with the EF outbox the messages are stored in the
// same transaction as the order change and delivered afterwards.

internal static class OrderLines
{
	public static List<OrderLineItem> Of(Order order) => order.OrderItems
		.Select(i => new OrderLineItem { ProductId = i.ProductId.Value, Quantity = i.Quantity, UnitPrice = i.Price })
		.ToList();
}

public class OrderPaidDomainEventHandler(IPublishEndpoint publish) : INotificationHandler<OrderPaidDomainEvent>
{
	public Task Handle(OrderPaidDomainEvent e, CancellationToken ct) =>
		publish.Publish(new OrderPaidEvent
		{
			OrderId = e.Order.Id.Value,
			CustomerId = e.Order.CoustomerId.Value,
			CustomerEmail = e.Order.CustomerEmail,
			CustomerName = e.Order.CustomerName,
			Amount = e.Order.TotalPrice,
			CouponCode = e.Order.CouponCode,
			CouponDiscount = e.Order.CouponDiscount,
			ShippingCost = e.Order.ShippingCost,
			TaxAmount = e.Order.TaxAmount,
			LoyaltyDiscount = e.Order.LoyaltyDiscount,
			Items = OrderLines.Of(e.Order)
		}, ct);
}

public class OrderShippedDomainEventHandler(IPublishEndpoint publish) : INotificationHandler<OrderShippedDomainEvent>
{
	public Task Handle(OrderShippedDomainEvent e, CancellationToken ct) =>
		publish.Publish(new OrderShippedEvent
		{
			OrderId = e.Order.Id.Value,
			CustomerId = e.Order.CoustomerId.Value,
			CustomerEmail = e.Order.CustomerEmail,
			CustomerName = e.Order.CustomerName,
			Carrier = e.Order.Carrier!,
			TrackingNumber = e.Order.TrackingNumber!
		}, ct);
}

public class OrderDeliveredDomainEventHandler(IPublishEndpoint publish) : INotificationHandler<OrderDeliveredDomainEvent>
{
	public Task Handle(OrderDeliveredDomainEvent e, CancellationToken ct) =>
		publish.Publish(new OrderDeliveredEvent
		{
			OrderId = e.Order.Id.Value,
			CustomerId = e.Order.CoustomerId.Value,
			CustomerEmail = e.Order.CustomerEmail,
			CustomerName = e.Order.CustomerName,
			// Points are earned on what was paid for the goods, not on shipping
			Amount = Math.Max(0, e.Order.TotalPrice - e.Order.ShippingCost),
			Items = OrderLines.Of(e.Order)
		}, ct);
}

public class OrderCancelledDomainEventHandler(IPublishEndpoint publish) : INotificationHandler<OrderCancelledDomainEvent>
{
	public Task Handle(OrderCancelledDomainEvent e, CancellationToken ct) =>
		publish.Publish(new OrderCancelledEvent
		{
			OrderId = e.Order.Id.Value,
			CustomerId = e.Order.CoustomerId.Value,
			CustomerEmail = e.Order.CustomerEmail,
			CustomerName = e.Order.CustomerName,
			Reason = e.Order.CancellationReason ?? string.Empty,
			CouponCode = e.Order.CouponCode,
			WasPaid = e.WasPaid
		}, ct);
}

public class ReturnStatusChangedDomainEventHandler(IPublishEndpoint publish) : INotificationHandler<ReturnStatusChangedDomainEvent>
{
	public Task Handle(ReturnStatusChangedDomainEvent e, CancellationToken ct) =>
		publish.Publish(new ReturnStatusChangedEvent
		{
			ReturnId = e.Return.Id,
			OrderId = e.Return.OrderId.Value,
			CustomerId = e.Return.CustomerId.Value,
			CustomerEmail = e.Return.CustomerEmail,
			CustomerName = e.Return.CustomerName,
			Status = e.Return.Status.ToString(),
			Note = e.Return.RejectionReason,
			RefundAmount = e.Return.RefundAmount
		}, ct);
}

public class ReturnCompletedDomainEventHandler(IPublishEndpoint publish) : INotificationHandler<ReturnCompletedDomainEvent>
{
	public Task Handle(ReturnCompletedDomainEvent e, CancellationToken ct) =>
		publish.Publish(new ReturnCompletedEvent
		{
			ReturnId = e.Return.Id,
			OrderId = e.Return.OrderId.Value,
			CustomerId = e.Return.CustomerId.Value,
			CustomerEmail = e.Return.CustomerEmail,
			CustomerName = e.Return.CustomerName,
			RefundAmount = e.Return.RefundAmount,
			Items = e.Return.Items.Select(i => new OrderLineItem
			{
				ProductId = i.ProductId.Value,
				Quantity = i.Quantity,
				UnitPrice = i.UnitRefund
			}).ToList()
		}, ct);
}
