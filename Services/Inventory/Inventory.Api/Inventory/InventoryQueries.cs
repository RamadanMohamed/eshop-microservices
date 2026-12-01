using BuildingBlocks.Pagination;
using Marten.Pagination;

namespace Inventory.Api.Inventory;

public record InventoryItemDto(Guid ProductId, string ProductName, int OnHand, int Reserved,
							   int Available, int ReorderLevel, bool IsLowStock, DateTime UpdatedAt);

public static class InventoryMapping
{
	public static InventoryItemDto ToDto(this InventoryItem item) =>
		new(item.Id, item.ProductName, item.OnHand, item.Reserved, item.Available,
			item.ReorderLevel, item.IsLowStock, item.UpdatedAt);
}

// ── List all items (paged) ──────────────────────────────────────────────────
public record GetInventoryQuery(int PageIndex = 0, int PageSize = 20) : IQuery<GetInventoryResult>;
public record GetInventoryResult(PaginatedResult<InventoryItemDto> Items);

public class GetInventoryHandler(IQuerySession session) : IQueryHandler<GetInventoryQuery, GetInventoryResult>
{
	public async Task<GetInventoryResult> Handle(GetInventoryQuery query, CancellationToken ct)
	{
		var page = await session.Query<InventoryItem>()
			.OrderBy(i => i.ProductName)
			.ToPagedListAsync(query.PageIndex + 1, query.PageSize, ct);

		return new GetInventoryResult(new PaginatedResult<InventoryItemDto>(
			query.PageIndex, query.PageSize, page.TotalItemCount, page.Select(i => i.ToDto())));
	}
}

// ── One item ────────────────────────────────────────────────────────────────
public record GetInventoryItemQuery(Guid ProductId) : IQuery<GetInventoryItemResult>;
public record GetInventoryItemResult(InventoryItemDto Item);

public class GetInventoryItemHandler(IQuerySession session) : IQueryHandler<GetInventoryItemQuery, GetInventoryItemResult>
{
	public async Task<GetInventoryItemResult> Handle(GetInventoryItemQuery query, CancellationToken ct)
	{
		var item = await session.LoadAsync<InventoryItem>(query.ProductId, ct)
			?? throw new InventoryItemNotFoundException(query.ProductId);
		return new GetInventoryItemResult(item.ToDto());
	}
}

// ── Items at or below their reorder level ───────────────────────────────────
public record GetLowStockQuery : IQuery<GetLowStockResult>;
public record GetLowStockResult(IEnumerable<InventoryItemDto> Items);

public class GetLowStockHandler(IQuerySession session) : IQueryHandler<GetLowStockQuery, GetLowStockResult>
{
	public async Task<GetLowStockResult> Handle(GetLowStockQuery query, CancellationToken ct)
	{
		var items = await session.Query<InventoryItem>()
			// Marten can't translate arithmetic inside a filter ("OnHand - Reserved"), but Available is stored in the
			// document (it's serialized on every save), so compare the two stored fields directly.
			.Where(i => i.Available <= i.ReorderLevel)
			.OrderBy(i => i.ProductName)
			.ToListAsync(ct);
		return new GetLowStockResult(items.Select(i => i.ToDto()));
	}
}

// ── Stock history for one product ───────────────────────────────────────────
public record GetStockMovementsQuery(Guid ProductId, int Take = 50) : IQuery<GetStockMovementsResult>;
public record GetStockMovementsResult(IEnumerable<StockMovement> Movements);

public class GetStockMovementsHandler(IQuerySession session) : IQueryHandler<GetStockMovementsQuery, GetStockMovementsResult>
{
	public async Task<GetStockMovementsResult> Handle(GetStockMovementsQuery query, CancellationToken ct)
	{
		var movements = await session.Query<StockMovement>()
			.Where(m => m.ProductId == query.ProductId)
			.OrderByDescending(m => m.CreatedAt)
			.Take(Math.Clamp(query.Take, 1, 500))
			.ToListAsync(ct);
		return new GetStockMovementsResult(movements);
	}
}

// ── Reservation held for an order ───────────────────────────────────────────
public record GetReservationQuery(Guid OrderId) : IQuery<GetReservationResult>;
public record GetReservationResult(StockReservation Reservation);

public class GetReservationHandler(IQuerySession session) : IQueryHandler<GetReservationQuery, GetReservationResult>
{
	public async Task<GetReservationResult> Handle(GetReservationQuery query, CancellationToken ct)
	{
		var reservation = await session.LoadAsync<StockReservation>(query.OrderId, ct)
			?? throw new BuildingBlocks.Exceptions.NotFoundException("StockReservation", query.OrderId);
		return new GetReservationResult(reservation);
	}
}
