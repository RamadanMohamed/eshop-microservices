using BuildingBlocks.Messaging.Events;

namespace Inventory.Api.Services;

public record ReservationOutcome(bool Succeeded, string? FailureReason);

/// <summary>
/// All stock-changing operations. Each method loads, changes and saves in one Marten
/// session (one transaction). InventoryItem uses optimistic concurrency, so two
/// orders racing for the last unit can't both win: the loser gets a
/// ConcurrencyException and its message is retried.
/// </summary>
public class StockService(IDocumentSession session, ILogger<StockService> logger)
{
	public async Task<ReservationOutcome?> Reserve(Guid orderId, IReadOnlyCollection<OrderLineItem> items, CancellationToken ct)
	{
		var existing = await session.LoadAsync<StockReservation>(orderId, ct);
		if (existing is not null)
		{
			// Duplicate message: report the outcome we already decided
			return existing.Status switch
			{
				ReservationStatus.Failed => new ReservationOutcome(false, existing.FailureReason),
				ReservationStatus.Released => null, // order already compensated, nothing to report
				_ => new ReservationOutcome(true, null)
			};
		}

		var lines = items
			.GroupBy(i => i.ProductId)
			.Select(g => new ReservationLine { ProductId = g.Key, Quantity = g.Sum(i => i.Quantity) })
			.ToList();

		var stock = (await session.LoadManyAsync<InventoryItem>(ct, lines.Select(l => l.ProductId).ToArray()))
			.ToDictionary(s => s.Id);

		var failure = FindShortage(lines, stock, items);
		var reservation = new StockReservation { Id = orderId, Lines = lines };

		if (failure is not null)
		{
			reservation.Status = ReservationStatus.Failed;
			reservation.FailureReason = failure;
			session.Store(reservation);
			await session.SaveChangesAsync(ct);
			logger.LogWarning("Stock reservation failed for order {OrderId}: {Reason}", orderId, failure);
			return new ReservationOutcome(false, failure);
		}

		foreach (var line in lines)
		{
			var item = stock[line.ProductId];
			item.Reserved += line.Quantity;
			item.UpdatedAt = DateTime.UtcNow;
			session.Store(item);
			session.Store(Movement(line.ProductId, StockMovementType.Reserved, line.Quantity, orderId));
		}

		reservation.Status = ReservationStatus.Reserved;
		session.Store(reservation);
		await session.SaveChangesAsync(ct);
		logger.LogInformation("Stock reserved for order {OrderId}", orderId);
		return new ReservationOutcome(true, null);
	}

	public Task Release(Guid orderId, CancellationToken ct) =>
		CloseReservation(orderId, ReservationStatus.Released, ct);

	public Task Commit(Guid orderId, CancellationToken ct) =>
		CloseReservation(orderId, ReservationStatus.Committed, ct);

	public async Task Restock(Guid returnId, Guid orderId, IEnumerable<OrderLineItem> items, CancellationToken ct)
	{
		if (await session.LoadAsync<ProcessedReturn>(returnId, ct) is not null)
			return; // already restocked

		foreach (var line in items.GroupBy(i => i.ProductId))
		{
			var item = await session.LoadAsync<InventoryItem>(line.Key, ct);
			if (item is null)
			{
				logger.LogWarning("Return {ReturnId}: product {ProductId} is not stocked, skipping restock", returnId, line.Key);
				continue;
			}

			var quantity = line.Sum(i => i.Quantity);
			item.OnHand += quantity;
			item.UpdatedAt = DateTime.UtcNow;
			session.Store(item);
			session.Store(Movement(item.Id, StockMovementType.Returned, quantity, orderId, $"Return {returnId}"));
		}

		session.Store(new ProcessedReturn { Id = returnId });
		await session.SaveChangesAsync(ct);
		logger.LogInformation("Return {ReturnId} restocked", returnId);
	}

	public async Task<InventoryItem> Adjust(Guid productId, int quantityChange, StockMovementType type, string? reason, CancellationToken ct)
	{
		var item = await session.LoadAsync<InventoryItem>(productId, ct)
			?? throw new InventoryItemNotFoundException(productId);

		if (item.OnHand + quantityChange < item.Reserved)
			throw new BuildingBlocks.Exceptions.BadRequestException(
				$"Cannot reduce on-hand stock below the {item.Reserved} units reserved for open orders.");

		item.OnHand += quantityChange;
		item.UpdatedAt = DateTime.UtcNow;
		session.Store(item);
		session.Store(Movement(productId, type, quantityChange, null, reason));
		await session.SaveChangesAsync(ct);
		return item;
	}

	private async Task CloseReservation(Guid orderId, ReservationStatus newStatus, CancellationToken ct)
	{
		var reservation = await session.LoadAsync<StockReservation>(orderId, ct);
		if (reservation is null || reservation.Status != ReservationStatus.Reserved)
			return; // nothing held (failed, already released/committed, or unknown order)

		var stock = (await session.LoadManyAsync<InventoryItem>(ct, reservation.Lines.Select(l => l.ProductId).ToArray()))
			.ToDictionary(s => s.Id);

		foreach (var line in reservation.Lines)
		{
			if (!stock.TryGetValue(line.ProductId, out var item))
				continue;

			item.Reserved = Math.Max(0, item.Reserved - line.Quantity);
			if (newStatus == ReservationStatus.Committed)
				item.OnHand -= line.Quantity;
			item.UpdatedAt = DateTime.UtcNow;
			session.Store(item);

			var type = newStatus == ReservationStatus.Committed ? StockMovementType.Shipped : StockMovementType.Released;
			var quantity = newStatus == ReservationStatus.Committed ? -line.Quantity : line.Quantity;
			session.Store(Movement(line.ProductId, type, quantity, orderId));
		}

		reservation.Status = newStatus;
		reservation.UpdatedAt = DateTime.UtcNow;
		session.Store(reservation);
		await session.SaveChangesAsync(ct);
		logger.LogInformation("Reservation for order {OrderId} {Status}", orderId, newStatus);
	}

	private static string? FindShortage(List<ReservationLine> lines,
										Dictionary<Guid, InventoryItem> stock,
										IReadOnlyCollection<OrderLineItem> items)
	{
		foreach (var line in lines)
		{
			var name = items.First(i => i.ProductId == line.ProductId).ProductName;
			var label = string.IsNullOrWhiteSpace(name) ? line.ProductId.ToString() : name;

			if (!stock.TryGetValue(line.ProductId, out var item))
				return $"{label} is not stocked.";
			if (item.Available < line.Quantity)
				return $"Not enough stock for {label}: {item.Available} available, {line.Quantity} requested.";
		}
		return null;
	}

	private static StockMovement Movement(Guid productId, StockMovementType type, int quantity, Guid? orderId, string? reason = null) =>
		new() { ProductId = productId, Type = type, Quantity = quantity, OrderId = orderId, Reason = reason };
}
