namespace Basket.Api.Models
{
	public class ShoppingCart
	{
		public string UserName { get; set; } = default!;
		public List<ShoppingCartItem> Items { get; set; } = new();

		// Order-level coupon code (validated by the Discount service)
		public string? CouponCode { get; set; }
		public decimal CouponDiscount { get; set; }

		/// <summary>Items total after per-product discounts.</summary>
		public decimal SubTotal => Items.Sum(x => (x.Price - x.Discount) * x.Quantity);

		/// <summary>What the customer pays (before any loyalty points chosen at checkout).</summary>
		public decimal TotalPrice => Math.Max(0, SubTotal - CouponDiscount);

        public ShoppingCart(string userName)
        {
			UserName = userName;

		}
        public ShoppingCart()
        {

        }

		public void ApplyCoupon(string code, decimal discount)
		{
			CouponCode = code;
			CouponDiscount = Math.Clamp(discount, 0, SubTotal);
		}

		public void RemoveCoupon()
		{
			CouponCode = null;
			CouponDiscount = 0;
		}
    }
}
