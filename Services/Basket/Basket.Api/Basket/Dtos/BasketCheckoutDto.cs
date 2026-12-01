namespace Basket.Api.Basket.Dtos
{
	public class BasketCheckoutDto
	{
		public string UserName { get; set; } = default;
		public Guid CustomerId { get; set; } = default;
		public decimal TotalPrice { get; set; } = default;

		//Shiping Billing Addressing
		public string FirstName { get; set; } = default;
		public string LastName { get; set; } = default;
		public string EmailAddress { get; set; } = default;
		public string AddressLine { get; set; } = default;
		public string Country { get; set; } = default;
		public string State { get; set; } = default;
		public string ZipCode { get; set; } = default;

		//Payment
		public string CardName { get; set; } = default;
		public string CardNumber { get; set; } = default;
		public string Expiration { get; set; } = default;
		public string CVV { get; set; } = default;
		public int PaymentMethod { get; set; } = default;

		// Loyalty points the customer chose to spend on this order (0 = none)
		public int LoyaltyPointsToRedeem { get; set; }

		// Shipping method code from the quote (e.g. "STANDARD"); cheapest when empty
		public string? ShippingMethod { get; set; }
	}
}
