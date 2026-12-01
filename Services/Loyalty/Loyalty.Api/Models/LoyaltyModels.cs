namespace Loyalty.Api.Models;

public enum LoyaltyTier
{
	Bronze = 1,
	Silver = 2,
	Gold = 3
}

/// <summary>A customer's points balance. The document Id is the CustomerId.</summary>
public class LoyaltyAccount
{
	public Guid Id { get; set; }

	/// <summary>Points the customer can spend now.</summary>
	public int PointsBalance { get; set; }

	/// <summary>All points ever earned (never decreases on redemption); decides the tier.</summary>
	public int LifetimePoints { get; set; }

	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
	public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

	public LoyaltyTier Tier => LoyaltyRules.TierFor(LifetimePoints);
}

public enum LoyaltyTransactionType
{
	Earned = 1,              // order delivered
	Redeemed = 2,            // spent at checkout
	RedemptionRefunded = 3,  // order failed/cancelled, spent points given back
	Reversed = 4,            // order returned, earned points taken back
	Adjusted = 5             // manual change by support
}

/// <summary>
/// One change to a balance. The Id is built from the order and the type
/// (e.g. "{orderId}:Earned"), so a repeated message can't apply the same change twice.
/// </summary>
public class LoyaltyTransaction
{
	public string Id { get; set; } = default!;
	public Guid CustomerId { get; set; }
	public Guid? OrderId { get; set; }
	public LoyaltyTransactionType Type { get; set; }

	/// <summary>Positive adds points, negative removes them.</summary>
	public int Points { get; set; }

	/// <summary>Order total the points were earned on (used to reverse them proportionally on returns).</summary>
	public decimal? OrderAmount { get; set; }

	public string Description { get; set; } = string.Empty;
	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public static class LoyaltyRules
{
	public const int PointsPerCurrencyUnit = 1;      // 1 point per $1 spent (before tier bonus)
	public const decimal PointValue = 0.01m;         // 1 point = $0.01 when redeemed
	public const int MinimumRedemption = 100;        // must redeem at least 100 points
	public const int SilverThreshold = 1_000;        // lifetime points
	public const int GoldThreshold = 5_000;

	public static LoyaltyTier TierFor(int lifetimePoints) =>
		lifetimePoints >= GoldThreshold ? LoyaltyTier.Gold
		: lifetimePoints >= SilverThreshold ? LoyaltyTier.Silver
		: LoyaltyTier.Bronze;

	public static decimal Multiplier(LoyaltyTier tier) => tier switch
	{
		LoyaltyTier.Gold => 1.5m,
		LoyaltyTier.Silver => 1.25m,
		_ => 1m
	};

	public static int PointsFor(decimal amount, LoyaltyTier tier) =>
		(int)Math.Floor(Math.Max(0, amount) * PointsPerCurrencyUnit * Multiplier(tier));

	public static string TransactionId(Guid orderOrReturnId, LoyaltyTransactionType type) =>
		$"{orderOrReturnId}:{type}";
}
