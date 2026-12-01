using Catalog.Api.Models;
using Discount.Grpc.Models;
using Discount.Grpc.Services;
using Loyalty.Api.Models;
using Shipping.Api.Models;

namespace Services.UnitTests;

public class CouponCodeEvaluatorTests
{
	private static readonly DateTime Now = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);

	private static CouponCode Percent(decimal value, decimal? cap = null) => new()
	{
		Code = "TEST", Description = "test", DiscountType = CouponDiscountType.Percentage, Value = value,
		MaximumDiscountAmount = cap, IsActive = true
	};

	[Fact]
	public void Percentage_is_applied_and_capped()
	{
		Assert.Equal(25m, CouponCodeEvaluator.Evaluate(Percent(10), 250m, Now).DiscountAmount);
		Assert.Equal(100m, CouponCodeEvaluator.Evaluate(Percent(10, cap: 100), 5_000m, Now).DiscountAmount);
	}

	[Fact]
	public void Fixed_amount_never_exceeds_the_order()
	{
		var coupon = new CouponCode { Code = "F", DiscountType = CouponDiscountType.FixedAmount, Value = 50, IsActive = true };
		Assert.Equal(30m, CouponCodeEvaluator.Evaluate(coupon, 30m, Now).DiscountAmount);
	}

	[Theory]
	[InlineData("inactive")]
	[InlineData("expired")]
	[InlineData("notStarted")]
	[InlineData("usedUp")]
	[InlineData("belowMinimum")]
	public void Invalid_codes_give_no_discount(string reason)
	{
		var coupon = Percent(10);
		switch (reason)
		{
			case "inactive": coupon.IsActive = false; break;
			case "expired": coupon.ExpiresAt = Now.AddDays(-1); break;
			case "notStarted": coupon.StartsAt = Now.AddDays(1); break;
			case "usedUp": coupon.MaxUses = 5; coupon.UsedCount = 5; break;
			case "belowMinimum": coupon.MinimumOrderAmount = 1_000; break;
		}

		var result = CouponCodeEvaluator.Evaluate(coupon, 500m, Now);
		Assert.False(result.IsValid);
		Assert.Equal(0m, result.DiscountAmount);
	}

	[Fact]
	public void Unknown_code_is_invalid() =>
		Assert.False(CouponCodeEvaluator.Evaluate(null, 100m, Now).IsValid);
}

public class TaxRateTests
{
	private static readonly TaxRate[] Rates =
	[
		new() { Country = "United States", State = "California", Rate = 0.0725m },
		new() { Country = "Canada", State = null, Rate = 0.05m },
		new() { Country = "Canada", State = "Ontario", Rate = 0.13m }
	];

	[Fact]
	public void State_rate_wins_over_country_rate()
	{
		Assert.Equal(0.13m, TaxCalculator.Find(Rates, "Canada", "ontario")!.Rate);
		Assert.Equal(0.05m, TaxCalculator.Find(Rates, "canada", "Quebec")!.Rate);
	}

	[Fact]
	public void No_rate_for_unknown_places() =>
		Assert.Null(TaxCalculator.Find(Rates, "United States", "Oregon"));
}

public class LoyaltyRulesTests
{
	[Theory]
	[InlineData(0, LoyaltyTier.Bronze)]
	[InlineData(999, LoyaltyTier.Bronze)]
	[InlineData(1_000, LoyaltyTier.Silver)]
	[InlineData(5_000, LoyaltyTier.Gold)]
	public void Tier_follows_lifetime_points(int points, LoyaltyTier expected) =>
		Assert.Equal(expected, LoyaltyRules.TierFor(points));

	[Fact]
	public void Higher_tiers_earn_more_points()
	{
		Assert.Equal(100, LoyaltyRules.PointsFor(100.99m, LoyaltyTier.Bronze));
		Assert.Equal(125, LoyaltyRules.PointsFor(100m, LoyaltyTier.Silver));
		Assert.Equal(150, LoyaltyRules.PointsFor(100m, LoyaltyTier.Gold));
		Assert.Equal(0, LoyaltyRules.PointsFor(-5m, LoyaltyTier.Gold));
	}

	[Fact]
	public void Transaction_ids_are_deterministic_per_order_and_type()
	{
		var order = Guid.NewGuid();
		Assert.Equal(LoyaltyRules.TransactionId(order, LoyaltyTransactionType.Earned),
					 LoyaltyRules.TransactionId(order, LoyaltyTransactionType.Earned));
		Assert.NotEqual(LoyaltyRules.TransactionId(order, LoyaltyTransactionType.Earned),
						LoyaltyRules.TransactionId(order, LoyaltyTransactionType.Redeemed));
	}
}

public class ShippingMethodTests
{
	private static readonly ShippingMethod Standard = new()
	{
		Id = "STANDARD", Name = "Standard", BaseCost = 5.99m, CostPerItem = 0.5m, FreeOverAmount = 100m,
		Countries = ["United States"]
	};

	[Fact]
	public void Cost_adds_per_extra_item_and_is_free_over_threshold()
	{
		Assert.Equal(5.99m, Standard.CostFor(20m, 1));
		Assert.Equal(6.99m, Standard.CostFor(20m, 3));
		Assert.Equal(0m, Standard.CostFor(100m, 3));
	}

	[Fact]
	public void Only_serves_listed_countries()
	{
		Assert.True(Standard.Serves("united states"));
		Assert.False(Standard.Serves("UK"));
		Assert.True(new ShippingMethod { Id = "ANY", Name = "Anywhere" }.Serves("UK"));
	}
}

public class SalePriceTests
{
	[Fact]
	public void Sale_price_applies_only_inside_its_window()
	{
		var now = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
		var product = new Product
		{
			Name = "Phone", ImageFile = "p.png", Price = 100m, SalePrice = 80m,
			SaleStartsAt = now.AddDays(1), SaleEndsAt = now.AddDays(10)
		};

		product.RefreshPrice(now);
		Assert.Equal(100m, product.CurrentPrice);
		Assert.False(product.IsOnSale);

		Assert.True(product.RefreshPrice(now.AddDays(2)));   // sale started: price changed
		Assert.Equal(80m, product.CurrentPrice);
		Assert.True(product.IsOnSale);

		Assert.False(product.RefreshPrice(now.AddDays(3)));  // unchanged
		Assert.True(product.RefreshPrice(now.AddDays(11)));  // sale ended
		Assert.Equal(100m, product.CurrentPrice);
	}

	[Fact]
	public void Sale_price_above_list_price_is_ignored()
	{
		var product = new Product { Name = "Phone", ImageFile = "p.png", Price = 100m, SalePrice = 120m };
		product.RefreshPrice(DateTime.UtcNow);
		Assert.Equal(100m, product.CurrentPrice);
	}
}
