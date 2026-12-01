namespace Inventory.Api.Models;

public enum ReservationStatus
{
	Reserved = 1,
	Failed = 2,
	Released = 3,
	Committed = 4
}

/// <summary>
/// Stock held for one order. The document Id is the OrderId, which makes every
/// reserve/release/commit message idempotent: a repeated message finds the
/// existing reservation instead of reserving twice.
/// </summary>
public class StockReservation
{
	public Guid Id { get; set; }
	public ReservationStatus Status { get; set; }
	public string? FailureReason { get; set; }
	public List<ReservationLine> Lines { get; set; } = new();
	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
	public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class ReservationLine
{
	public Guid ProductId { get; set; }
	public int Quantity { get; set; }
}
