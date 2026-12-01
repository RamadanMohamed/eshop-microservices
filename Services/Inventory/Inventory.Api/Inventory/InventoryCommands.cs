using BuildingBlocks.Exceptions;
using Inventory.Api.Services;

namespace Inventory.Api.Inventory;

// ── Create a stock record for a product ─────────────────────────────────────
public record CreateInventoryItemCommand(Guid ProductId, string ProductName, int OnHand, int ReorderLevel)
	: ICommand<CreateInventoryItemResult>;
public record CreateInventoryItemResult(Guid ProductId);

public class CreateInventoryItemValidator : AbstractValidator<CreateInventoryItemCommand>
{
	public CreateInventoryItemValidator()
	{
		RuleFor(x => x.ProductId).NotEmpty();
		RuleFor(x => x.ProductName).NotEmpty().MaximumLength(150);
		RuleFor(x => x.OnHand).GreaterThanOrEqualTo(0);
		RuleFor(x => x.ReorderLevel).GreaterThanOrEqualTo(0);
	}
}

public class CreateInventoryItemHandler(IDocumentSession session)
	: ICommandHandler<CreateInventoryItemCommand, CreateInventoryItemResult>
{
	public async Task<CreateInventoryItemResult> Handle(CreateInventoryItemCommand command, CancellationToken ct)
	{
		if (await session.LoadAsync<InventoryItem>(command.ProductId, ct) is not null)
			throw new BadRequestException($"Product {command.ProductId} already has a stock record.");

		session.Insert(new InventoryItem
		{
			Id = command.ProductId,
			ProductName = command.ProductName,
			OnHand = command.OnHand,
			ReorderLevel = command.ReorderLevel
		});
		if (command.OnHand > 0)
			session.Store(new StockMovement
			{
				ProductId = command.ProductId,
				Type = StockMovementType.Received,
				Quantity = command.OnHand,
				Reason = "Initial stock"
			});

		await session.SaveChangesAsync(ct);
		return new CreateInventoryItemResult(command.ProductId);
	}
}

// ── Change name / reorder level ─────────────────────────────────────────────
public record UpdateInventoryItemCommand(Guid ProductId, string ProductName, int ReorderLevel)
	: ICommand<UpdateInventoryItemResult>;
public record UpdateInventoryItemResult(bool IsSuccess);

public class UpdateInventoryItemValidator : AbstractValidator<UpdateInventoryItemCommand>
{
	public UpdateInventoryItemValidator()
	{
		RuleFor(x => x.ProductId).NotEmpty();
		RuleFor(x => x.ProductName).NotEmpty().MaximumLength(150);
		RuleFor(x => x.ReorderLevel).GreaterThanOrEqualTo(0);
	}
}

public class UpdateInventoryItemHandler(IDocumentSession session)
	: ICommandHandler<UpdateInventoryItemCommand, UpdateInventoryItemResult>
{
	public async Task<UpdateInventoryItemResult> Handle(UpdateInventoryItemCommand command, CancellationToken ct)
	{
		var item = await session.LoadAsync<InventoryItem>(command.ProductId, ct)
			?? throw new InventoryItemNotFoundException(command.ProductId);

		item.ProductName = command.ProductName;
		item.ReorderLevel = command.ReorderLevel;
		item.UpdatedAt = DateTime.UtcNow;
		session.Store(item);
		await session.SaveChangesAsync(ct);
		return new UpdateInventoryItemResult(true);
	}
}

// ── Receive stock or correct it ─────────────────────────────────────────────
public record AdjustStockCommand(Guid ProductId, int QuantityChange, string Reason)
	: ICommand<AdjustStockResult>;
public record AdjustStockResult(InventoryItemDto Item);

public class AdjustStockValidator : AbstractValidator<AdjustStockCommand>
{
	public AdjustStockValidator()
	{
		RuleFor(x => x.ProductId).NotEmpty();
		RuleFor(x => x.QuantityChange).NotEqual(0).WithMessage("QuantityChange must not be zero");
		RuleFor(x => x.Reason).NotEmpty().MaximumLength(250);
	}
}

public class AdjustStockHandler(StockService stock) : ICommandHandler<AdjustStockCommand, AdjustStockResult>
{
	public async Task<AdjustStockResult> Handle(AdjustStockCommand command, CancellationToken ct)
	{
		// Positive change = goods received, negative = written off / corrected
		var type = command.QuantityChange > 0 ? StockMovementType.Received : StockMovementType.Adjusted;
		var item = await stock.Adjust(command.ProductId, command.QuantityChange, type, command.Reason, ct);
		return new AdjustStockResult(item.ToDto());
	}
}

// ── Remove a stock record ───────────────────────────────────────────────────
public record DeleteInventoryItemCommand(Guid ProductId) : ICommand<DeleteInventoryItemResult>;
public record DeleteInventoryItemResult(bool IsSuccess);

public class DeleteInventoryItemHandler(IDocumentSession session)
	: ICommandHandler<DeleteInventoryItemCommand, DeleteInventoryItemResult>
{
	public async Task<DeleteInventoryItemResult> Handle(DeleteInventoryItemCommand command, CancellationToken ct)
	{
		var item = await session.LoadAsync<InventoryItem>(command.ProductId, ct)
			?? throw new InventoryItemNotFoundException(command.ProductId);

		if (item.Reserved > 0)
			throw new BadRequestException($"{item.Reserved} units are reserved for open orders; release them first.");

		session.Delete(item);
		await session.SaveChangesAsync(ct);
		return new DeleteInventoryItemResult(true);
	}
}
