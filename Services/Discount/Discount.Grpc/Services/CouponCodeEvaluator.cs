using Discount.Grpc.Models;

namespace Discount.Grpc.Services
{
	public record CouponEvaluation(bool IsValid, decimal DiscountAmount, string Message);

	/// <summary>Decides whether a coupon code applies to an order total, and for how much.</summary>
	public static class CouponCodeEvaluator
	{
		public static string Normalize(string code) => code.Trim().ToUpperInvariant();

		public static CouponEvaluation Evaluate(CouponCode? coupon, decimal orderTotal, DateTime nowUtc)
		{
			if (coupon is null || !coupon.IsActive)
				return Invalid("This coupon code doesn't exist.");
			if (coupon.StartsAt is not null && nowUtc < coupon.StartsAt)
				return Invalid("This coupon code isn't active yet.");
			if (coupon.ExpiresAt is not null && nowUtc > coupon.ExpiresAt)
				return Invalid("This coupon code has expired.");
			if (coupon.MaxUses is not null && coupon.UsedCount >= coupon.MaxUses)
				return Invalid("This coupon code has been fully used.");
			if (orderTotal < coupon.MinimumOrderAmount)
				return Invalid($"This coupon code needs an order of at least {coupon.MinimumOrderAmount:0.00}.");

			var discount = coupon.DiscountType == CouponDiscountType.Percentage
				? Math.Round(orderTotal * coupon.Value / 100m, 2, MidpointRounding.AwayFromZero)
				: coupon.Value;

			if (coupon.MaximumDiscountAmount is not null)
				discount = Math.Min(discount, coupon.MaximumDiscountAmount.Value);

			discount = Math.Clamp(discount, 0, orderTotal);
			return new CouponEvaluation(true, discount, coupon.Description);
		}

		private static CouponEvaluation Invalid(string message) => new(false, 0, message);
	}
}
