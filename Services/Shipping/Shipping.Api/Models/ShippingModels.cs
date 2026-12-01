namespace Shipping.Api.Models;

/// <summary>A delivery option offered at checkout. The document Id is its code (e.g. "STANDARD").</summary>
public class ShippingMethod
{
	public string Id { get; set; } = default!;
	public string Name { get; set; } = default!;
	public decimal BaseCost { get; set; }
	public decimal CostPerItem { get; set; }

	/// <summary>Order subtotal from which this method is free (null = never free).</summary>
	public decimal? FreeOverAmount { get; set; }

	public int MinDays { get; set; }
	public int MaxDays { get; set; }

	/// <summary>Countries served (empty = everywhere).</summary>
	public List<string> Countries { get; set; } = new();

	public bool IsActive { get; set; } = true;
	public int SortOrder { get; set; }

	public bool Serves(string country) =>
		Countries.Count == 0 || Countries.Any(c => string.Equals(c, country?.Trim(), StringComparison.OrdinalIgnoreCase));

	public decimal CostFor(decimal subTotal, int itemCount) =>
		FreeOverAmount is not null && subTotal >= FreeOverAmount
			? 0
			: BaseCost + CostPerItem * Math.Max(0, itemCount - 1);
}

public enum ShipmentStatus
{
	LabelCreated = 1,
	InTransit = 2,
	OutForDelivery = 3,
	Delivered = 4,
	Exception = 5   // delay, damage, failed delivery attempt...
}

/// <summary>A shipped order's parcel and its tracking history. The document Id is the OrderId.</summary>
public class Shipment
{
	public Guid Id { get; set; }
	public Guid CustomerId { get; set; }
	public string Carrier { get; set; } = default!;
	public string TrackingNumber { get; set; } = default!;
	public ShipmentStatus Status { get; set; } = ShipmentStatus.LabelCreated;
	public List<TrackingEvent> Events { get; set; } = new();
	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
	public DateTime? DeliveredAt { get; set; }
}

public class TrackingEvent
{
	public DateTime At { get; set; } = DateTime.UtcNow;
	public ShipmentStatus Status { get; set; }
	public string? Location { get; set; }
	public string Description { get; set; } = string.Empty;
}
