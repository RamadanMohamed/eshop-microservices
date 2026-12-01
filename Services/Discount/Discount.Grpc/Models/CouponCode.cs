namespace Discount.Grpc.Models
{
	public enum CouponDiscountType
	{
		Percentage = 1,   // Value is a percent of the order total (e.g. 10 = 10%)
		FixedAmount = 2   // Value is an amount off the order total (e.g. 50 = $50)
	}

	/// <summary>
	/// A code the customer types at checkout (e.g. "WELCOME10") for a discount on the
	/// whole order. Separate from <see cref="Coupon"/>, which is an automatic per-product discount.
	/// </summary>
	public class CouponCode
	{
		public int Id { get; set; }
		public string Code { get; set; } = default!;
		public string Description { get; set; } = string.Empty;
		public CouponDiscountType DiscountType { get; set; }
		public decimal Value { get; set; }

		/// <summary>Order total required before the code applies.</summary>
		public decimal MinimumOrderAmount { get; set; }

		/// <summary>Cap for percentage codes (null = no cap).</summary>
		public decimal? MaximumDiscountAmount { get; set; }

		public DateTime? StartsAt { get; set; }
		public DateTime? ExpiresAt { get; set; }

		/// <summary>Total number of orders that may use the code (null = unlimited).</summary>
		public int? MaxUses { get; set; }

		/// <summary>Orders that paid with the code (cancelled orders give their use back).</summary>
		public int UsedCount { get; set; }

		public bool IsActive { get; set; } = true;
		public DateTime CreatedAt { get; set; }
	}

	/// <summary>One paid order that used a coupon code. OrderId is unique, which makes redemption idempotent.</summary>
	public class CouponRedemption
	{
		public int Id { get; set; }
		public int CouponCodeId { get; set; }
		public Guid OrderId { get; set; }
		public Guid CustomerId { get; set; }
		public decimal DiscountAmount { get; set; }
		public DateTime RedeemedAt { get; set; }

		/// <summary>Set when the order was cancelled and the use was given back.</summary>
		public DateTime? ReleasedAt { get; set; }
	}
}
