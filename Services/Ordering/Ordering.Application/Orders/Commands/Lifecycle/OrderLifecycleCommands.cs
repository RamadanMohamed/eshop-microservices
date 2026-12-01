using BuildingBlocks.CQRS;
using BuildingBlocks.Messaging.Events;
using FluentValidation;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Ordering.Application.Data;
using Ordering.Application.Exceptions;
using Ordering.Domain.Exceptions;
using Ordering.Domain.Models;
using Ordering.Domain.ValueObjects;

namespace Ordering.Application.Orders.Commands.Lifecycle;

public static class OrderLoader
{
	/// <summary>
	/// Always load the items: TotalPrice is computed from them and saved as a column,
	/// so saving an order loaded without its items would overwrite the total with 0.
	/// </summary>
	public static async Task<Order> Load(IApplicationDbContext db, Guid orderId, CancellationToken ct)
	{
		var id = OrderId.Of(orderId);
		return await db.Orders.Include(o => o.OrderItems).FirstOrDefaultAsync(o => o.Id == id, ct)
			?? throw new OrderNotFoundException(orderId);
	}
}

// ── Used by the order saga ──────────────────────────────────────────────────

public record MarkOrderPaidCommand(Guid OrderId, string TransactionId) : ICommand<bool>;

public class MarkOrderPaidHandler(IApplicationDbContext db) : ICommandHandler<MarkOrderPaidCommand, bool>
{
	public async Task<bool> Handle(MarkOrderPaidCommand command, CancellationToken ct)
	{
		var order = await OrderLoader.Load(db, command.OrderId, ct);
		order.MarkPaid(command.TransactionId);
		await db.SaveChangesAsync(ct);
		return true;
	}
}

/// <summary>Cancel from the saga (failed step or accepted cancellation request).</summary>
/// <returns>false when the order can no longer be cancelled (e.g. it already shipped).</returns>
public record CancelOrderCommand(Guid OrderId, string Reason) : ICommand<bool>;

public class CancelOrderHandler(IApplicationDbContext db) : ICommandHandler<CancelOrderCommand, bool>
{
	public async Task<bool> Handle(CancelOrderCommand command, CancellationToken ct)
	{
		var order = await OrderLoader.Load(db, command.OrderId, ct);
		try
		{
			order.Cancel(command.Reason);
		}
		catch (DomainException)
		{
			return false;
		}
		await db.SaveChangesAsync(ct);
		return true;
	}
}

// ── Used by the API ─────────────────────────────────────────────────────────

/// <summary>
/// Asks the saga to cancel a paid order. The saga releases stock, refunds the payment
/// and returns redeemed points, so the reply is "accepted", not "done".
/// </summary>
public record RequestOrderCancellationCommand(Guid OrderId, string Reason) : ICommand<RequestOrderCancellationResult>;
public record RequestOrderCancellationResult(bool Accepted);

public class RequestOrderCancellationValidator : AbstractValidator<RequestOrderCancellationCommand>
{
	public RequestOrderCancellationValidator()
	{
		RuleFor(x => x.OrderId).NotEmpty();
		RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
	}
}

public class RequestOrderCancellationHandler(IApplicationDbContext db, IPublishEndpoint publishEndpoint)
	: ICommandHandler<RequestOrderCancellationCommand, RequestOrderCancellationResult>
{
	public async Task<RequestOrderCancellationResult> Handle(RequestOrderCancellationCommand command, CancellationToken ct)
	{
		var order = await OrderLoader.Load(db, command.OrderId, ct);
		order.EnsureCanBeCancelled();

		// Goes to the transactional outbox; SaveChanges commits it
		await publishEndpoint.Publish(new OrderCancellationRequestedEvent
		{
			OrderId = command.OrderId,
			Reason = command.Reason
		}, ct);
		await db.SaveChangesAsync(ct);
		return new RequestOrderCancellationResult(true);
	}
}

public record ShipOrderCommand(Guid OrderId, string Carrier, string TrackingNumber) : ICommand<ShipOrderResult>;
public record ShipOrderResult(bool IsSuccess);

public class ShipOrderValidator : AbstractValidator<ShipOrderCommand>
{
	public ShipOrderValidator()
	{
		RuleFor(x => x.OrderId).NotEmpty();
		RuleFor(x => x.Carrier).NotEmpty().MaximumLength(100);
		RuleFor(x => x.TrackingNumber).NotEmpty().MaximumLength(100);
	}
}

public class ShipOrderHandler(IApplicationDbContext db) : ICommandHandler<ShipOrderCommand, ShipOrderResult>
{
	public async Task<ShipOrderResult> Handle(ShipOrderCommand command, CancellationToken ct)
	{
		var order = await OrderLoader.Load(db, command.OrderId, ct);
		order.Ship(command.Carrier, command.TrackingNumber);
		await db.SaveChangesAsync(ct);
		return new ShipOrderResult(true);
	}
}

public record DeliverOrderCommand(Guid OrderId) : ICommand<DeliverOrderResult>;
public record DeliverOrderResult(bool IsSuccess);

public class DeliverOrderHandler(IApplicationDbContext db) : ICommandHandler<DeliverOrderCommand, DeliverOrderResult>
{
	public async Task<DeliverOrderResult> Handle(DeliverOrderCommand command, CancellationToken ct)
	{
		var order = await OrderLoader.Load(db, command.OrderId, ct);
		order.Deliver();
		await db.SaveChangesAsync(ct);
		return new DeliverOrderResult(true);
	}
}
