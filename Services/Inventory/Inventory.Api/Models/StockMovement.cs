namespace Inventory.Api.Models;

public enum StockMovementType
{
	Received = 1,     // stock added (new item or delivery from supplier)
	Adjusted = 2,     // manual correction (damage, count, etc.)
	Reserved = 3,     // held for an order
	Released = 4,     // reservation given back
	Shipped = 5,      // left the warehouse with an order
	Returned = 6      // came back with a customer return
}

/// <summary>Audit trail entry: every change to an item's stock writes one.</summary>
public class StockMovement
{
	public Guid Id { get; set; } = Guid.NewGuid();
	public Guid ProductId { get; set; }
	public StockMovementType Type { get; set; }

	/// <summary>Change applied to OnHand (Received/Adjusted/Shipped/Returned) or Reserved (Reserved/Released).</summary>
	public int Quantity { get; set; }

	public Guid? OrderId { get; set; }
	public string? Reason { get; set; }
	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Marker that a customer return was already restocked (keeps restocking idempotent).</summary>
public class ProcessedReturn
{
	public Guid Id { get; set; }
	public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
}
