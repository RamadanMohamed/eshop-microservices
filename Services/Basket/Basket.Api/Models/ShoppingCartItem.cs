namespace Basket.Api.Models
{
	public class ShoppingCartItem
	{
		public int Quantity { get; set; } = default;
		public string Color { get; set; } = default;
		// Original unit price (never modified by discounts)
		public decimal Price { get; set; } = default;
		// Per-unit discount, recalculated every time the basket is stored
		public decimal Discount { get; set; } = default;
		public Guid ProductId { get; set; } = default;
		public string ProductName { get; set; } = default;
    }
}
