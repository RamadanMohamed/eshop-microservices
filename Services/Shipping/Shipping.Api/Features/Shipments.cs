using BuildingBlocks.Exceptions;
using BuildingBlocks.Marten.Outbox;
using BuildingBlocks.Messaging.Events;
using MassTransit;

namespace Shipping.Api.Features;

/// <summary>A shipped order gets a shipment record with its tracking number.</summary>
public class OrderShippedConsumer(IDocumentSession session, ILogger<OrderShippedConsumer> logger) : IConsumer<OrderShippedEvent>
{
	public async Task Consume(ConsumeContext<OrderShippedEvent> context)
	{
		var message = context.Message;
		if (await session.LoadAsync<Shipment>(message.OrderId, context.CancellationToken) is not null)
			return; // duplicate

		session.Insert(new Shipment
		{
			Id = message.OrderId,
			CustomerId = message.CustomerId,
			Carrier = message.Carrier,
			TrackingNumber = message.TrackingNumber,
			Events = [new TrackingEvent { Status = ShipmentStatus.LabelCreated, Description = "Shipping label created" }]
		});
		await session.SaveChangesAsync(context.CancellationToken);
		logger.LogInformation("Shipment created for order {OrderId}: {Carrier} {Tracking}",
			message.OrderId, message.Carrier, message.TrackingNumber);
	}
}

// ── Carrier tracking update (webhook-style, staff/integration only) ─────────
public record TrackingUpdateRequest(ShipmentStatus Status, string Description, string? Location);
public record AddTrackingEventCommand(Guid OrderId, TrackingUpdateRequest Update) : ICommand<Shipment>;

public class AddTrackingEventValidator : AbstractValidator<AddTrackingEventCommand>
{
	public AddTrackingEventValidator()
	{
		RuleFor(x => x.OrderId).NotEmpty();
		RuleFor(x => x.Update.Status).IsInEnum();
		RuleFor(x => x.Update.Description).NotEmpty().MaximumLength(250);
	}
}

public class AddTrackingEventHandler(IDocumentSession session) : ICommandHandler<AddTrackingEventCommand, Shipment>
{
	public async Task<Shipment> Handle(AddTrackingEventCommand command, CancellationToken ct)
	{
		var shipment = await session.LoadAsync<Shipment>(command.OrderId, ct)
			?? throw new NotFoundException("Shipment", command.OrderId);
		if (shipment.Status == ShipmentStatus.Delivered)
			throw new BadRequestException("This shipment was already delivered.");

		var update = command.Update;
		shipment.Events.Add(new TrackingEvent { Status = update.Status, Description = update.Description, Location = update.Location });
		shipment.Status = update.Status;

		if (update.Status == ShipmentStatus.Delivered)
		{
			shipment.DeliveredAt = DateTime.UtcNow;
			// Same transaction: Ordering marks the order delivered (which awards loyalty points)
			session.PublishToOutbox(new ShipmentDeliveredEvent { OrderId = shipment.Id, DeliveredAt = shipment.DeliveredAt.Value });
		}

		session.Store(shipment);
		await session.SaveChangesAsync(ct);
		return shipment;
	}
}

public class ShipmentEndpoints : ICarterModule
{
	public void AddRoutes(IEndpointRouteBuilder app)
	{
		var group = app.MapGroup("/shipments").WithTags("Shipments");

		group.MapGet("/{orderId:guid}", async (Guid orderId, IQuerySession session, ICurrentUser user, CancellationToken ct) =>
		{
			var shipment = await session.LoadAsync<Shipment>(orderId, ct)
				?? throw new NotFoundException("Shipment", orderId);
			user.EnsureCanAccess(shipment.CustomerId);
			return Results.Ok(shipment);
		}).WithSummary("Tracking for an order");

		group.MapGet("/", async (ShipmentStatus? status, int? take, IQuerySession session, CancellationToken ct) =>
		{
			IQueryable<Shipment> query = session.Query<Shipment>();
			if (status is not null)
				query = query.Where(s => s.Status == status);
			return Results.Ok(await query.OrderByDescending(s => s.CreatedAt).Take(Math.Clamp(take ?? 50, 1, 500)).ToListAsync(ct));
		}).RequireAuthorization(EShopPolicies.Admin);

		group.MapPost("/{orderId:guid}/tracking", async (Guid orderId, TrackingUpdateRequest update, ISender sender) =>
				Results.Ok(await sender.Send(new AddTrackingEventCommand(orderId, update))))
			.RequireAuthorization(EShopPolicies.Admin)
			.WithSummary("Record a carrier tracking update (Delivered completes the order)");
	}
}
