namespace Inventory.Api.Models;

/// <summary>Stock level of one product. The document Id is the catalog ProductId.</summary>
public class InventoryItem
{
	public Guid Id { get; set; }
	public string ProductName { get; set; } = string.Empty;

	/// <summary>Units physically in the warehouse.</summary>
	public int OnHand { get; set; }

	/// <summary>Units held for orders that haven't shipped yet.</summary>
	public int Reserved { get; set; }

	/// <summary>When Available falls to this level or below, the item is "low stock".</summary>
	public int ReorderLevel { get; set; }

	public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

	public int Available => OnHand - Reserved;
	public bool IsLowStock => Available <= ReorderLevel;
}
