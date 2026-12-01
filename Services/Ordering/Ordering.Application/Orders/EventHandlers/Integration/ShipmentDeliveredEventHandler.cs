using BuildingBlocks.Messaging.Events;
using MassTransit;
using MediatR;
using Microsoft.Extensions.Logging;
using Ordering.Application.Orders.Commands.Lifecycle;
using Ordering.Domain.Exceptions;

namespace Ordering.Application.Orders.EventHandlers.Integration;

/// <summary>The carrier delivered the parcel: complete the order (awards points, unlocks reviews and returns).</summary>
public class ShipmentDeliveredEventHandler(ISender sender, ILogger<ShipmentDeliveredEventHandler> logger)
	: IConsumer<ShipmentDeliveredEvent>
{
	public async Task Consume(ConsumeContext<ShipmentDeliveredEvent> context)
	{
		try
		{
			await sender.Send(new DeliverOrderCommand(context.Message.OrderId), context.CancellationToken);
		}
		catch (DomainException ex)
		{
			// Already delivered (e.g. marked by staff) or not shipped: nothing to do
			logger.LogWarning("Shipment delivered for order {OrderId} but it can't be completed: {Reason}",
				context.Message.OrderId, ex.Message);
		}
	}
}
