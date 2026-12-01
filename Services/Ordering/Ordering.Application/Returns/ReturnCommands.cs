using BuildingBlocks.CQRS;
using BuildingBlocks.Exceptions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Ordering.Application.Data;
using Ordering.Application.Orders.Commands.Lifecycle;
using Ordering.Application.Payments;
using Ordering.Domain.Models;
using Ordering.Domain.ValueObjects;

namespace Ordering.Application.Returns;

public static class ReturnPolicy
{
	public static readonly TimeSpan ReturnWindow = TimeSpan.FromDays(30);
}

internal static class ReturnLoader
{
	public static async Task<ReturnRequest> Load(IApplicationDbContext db, Guid returnId, CancellationToken ct) =>
		await db.ReturnRequests.Include(r => r.Items).FirstOrDefaultAsync(r => r.Id == returnId, ct)
		?? throw new NotFoundException("ReturnRequest", returnId);

	/// <summary>Quantity per product in this order's returns that match <paramref name="include"/>.</summary>
	public static async Task<Dictionary<ProductId, int>> Quantities(IApplicationDbContext db, OrderId orderId,
		Func<ReturnRequest, bool> include, CancellationToken ct)
	{
		var returns = await db.ReturnRequests.Include(r => r.Items)
			.Where(r => r.OrderId == orderId)
			.ToListAsync(ct);

		return returns.Where(include)
			.SelectMany(r => r.Items)
			.GroupBy(i => i.ProductId)
			.ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));
	}
}

// ── Customer asks to return items ───────────────────────────────────────────
public record ReturnLine(Guid ProductId, int Quantity);
public record RequestReturnCommand(Guid OrderId, List<ReturnLine> Items, string Reason) : ICommand<RequestReturnResult>;
public record RequestReturnResult(Guid ReturnId, decimal RefundAmount);

public class RequestReturnValidator : AbstractValidator<RequestReturnCommand>
{
	public RequestReturnValidator()
	{
		RuleFor(x => x.OrderId).NotEmpty();
		RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
		RuleFor(x => x.Items).NotEmpty().WithMessage("Choose at least one item to return");
		RuleForEach(x => x.Items).ChildRules(item =>
		{
			item.RuleFor(i => i.ProductId).NotEmpty();
			item.RuleFor(i => i.Quantity).GreaterThan(0);
		});
	}
}

public class RequestReturnHandler(IApplicationDbContext db) : ICommandHandler<RequestReturnCommand, RequestReturnResult>
{
	public async Task<RequestReturnResult> Handle(RequestReturnCommand command, CancellationToken ct)
	{
		var order = await OrderLoader.Load(db, command.OrderId, ct);
		order.EnsureCanBeReturned(DateTime.UtcNow, ReturnPolicy.ReturnWindow);

		var alreadyReturned = await ReturnLoader.Quantities(db, order.Id, r => r.Status != ReturnStatus.Rejected, ct);
		var requested = command.Items
			.GroupBy(i => ProductId.Of(i.ProductId))
			.ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));

		var request = ReturnRequest.Create(order, requested, alreadyReturned, command.Reason);
		db.ReturnRequests.Add(request);
		await db.SaveChangesAsync(ct);
		return new RequestReturnResult(request.Id, request.RefundAmount);
	}
}

// ── Staff approve / reject ──────────────────────────────────────────────────
public record ApproveReturnCommand(Guid ReturnId) : ICommand<ReturnActionResult>;
public record RejectReturnCommand(Guid ReturnId, string Reason) : ICommand<ReturnActionResult>;
public record ReturnActionResult(bool IsSuccess);

public class RejectReturnValidator : AbstractValidator<RejectReturnCommand>
{
	public RejectReturnValidator()
	{
		RuleFor(x => x.ReturnId).NotEmpty();
		RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
	}
}

public class ApproveReturnHandler(IApplicationDbContext db) : ICommandHandler<ApproveReturnCommand, ReturnActionResult>
{
	public async Task<ReturnActionResult> Handle(ApproveReturnCommand command, CancellationToken ct)
	{
		var request = await ReturnLoader.Load(db, command.ReturnId, ct);
		request.Approve();
		await db.SaveChangesAsync(ct);
		return new ReturnActionResult(true);
	}
}

public class RejectReturnHandler(IApplicationDbContext db) : ICommandHandler<RejectReturnCommand, ReturnActionResult>
{
	public async Task<ReturnActionResult> Handle(RejectReturnCommand command, CancellationToken ct)
	{
		var request = await ReturnLoader.Load(db, command.ReturnId, ct);
		request.Reject(command.Reason);
		await db.SaveChangesAsync(ct);
		return new ReturnActionResult(true);
	}
}

// ── Warehouse received the goods: refund, restock (via event), update order ──
public record CompleteReturnCommand(Guid ReturnId) : ICommand<CompleteReturnResult>;
public record CompleteReturnResult(string RefundTransactionId, decimal RefundAmount);

public class CompleteReturnHandler(IApplicationDbContext db, IPaymentGateway gateway)
	: ICommandHandler<CompleteReturnCommand, CompleteReturnResult>
{
	public async Task<CompleteReturnResult> Handle(CompleteReturnCommand command, CancellationToken ct)
	{
		var request = await ReturnLoader.Load(db, command.ReturnId, ct);
		if (request.Status != ReturnStatus.Approved)
			throw new BadRequestException($"Only approved returns can be completed (this one is {request.Status}).");

		var order = await OrderLoader.Load(db, request.OrderId.Value, ct);

		var refundId = "NO-CHARGE";
		var paidTransaction = order.PaymentTransactionId;
		if (request.RefundAmount > 0 && paidTransaction is not null and not "NO-CHARGE")
		{
			var refund = await gateway.RefundAsync(paidTransaction, request.RefundAmount, ct);
			if (!refund.Succeeded)
				throw new BadRequestException($"The refund failed: {refund.FailureReason}");
			refundId = refund.TransactionId!;
		}

		request.Complete(refundId); // raises ReturnCompleted → Inventory restocks, Loyalty reverses points

		var returned = await ReturnLoader.Quantities(db, order.Id,
			r => r.Status == ReturnStatus.Completed || r.Id == request.Id, ct);
		var fullyReturned = order.OrderItems
			.GroupBy(i => i.ProductId)
			.All(g => returned.GetValueOrDefault(g.Key) >= g.Sum(i => i.Quantity));
		order.MarkReturned(fullyReturned);

		await db.SaveChangesAsync(ct);
		return new CompleteReturnResult(refundId, request.RefundAmount);
	}
}
