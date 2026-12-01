
using BuildingBlocks.Messaging.Events;
using MassTransit;
using MediatR;
using Microsoft.Extensions.Logging;
using Ordering.Application.Data;
using Ordering.Domain.Events;

namespace Ordering.Application.Orders.EventHandlers.Domain;

/// <summary>
/// A new order starts the order saga (reserve stock → redeem points → take payment).
/// The event goes through the transactional outbox together with the order row.
/// </summary>
public class OrderCreatedEventHandler
	(IPublishEndpoint publishEndpoint,
	 IApplicationDbContext db,
	 ILogger<OrderCreatedEventHandler> logger)
	: INotificationHandler<OrderCreatedEvent>
{
	public async Task Handle(OrderCreatedEvent domainEvent, CancellationToken cancellationToken)
	{
		logger.LogInformation("Domain Event Handled{DomainEvent}",
							  domainEvent.GetType().Name);

		var order = domainEvent.order;
		var submitted = new OrderSubmittedEvent
		{
			OrderId = order.Id.Value,
			CustomerId = order.CoustomerId.Value,
			TotalAmount = order.TotalPrice,
			CouponCode = order.CouponCode,
			LoyaltyPointsToRedeem = order.LoyaltyPointsRedeemed,
			Items = order.OrderItems.Select(item => new OrderLineItem
			{
				ProductId = item.ProductId.Value,
				// Products are already tracked when the order came from a basket checkout
				ProductName = db.Products.Local.FirstOrDefault(p => p.Id == item.ProductId)?.Name ?? string.Empty,
				Quantity = item.Quantity,
				UnitPrice = item.Price
			}).ToList()
		};

		await publishEndpoint.Publish(submitted, cancellationToken);
	}
}
