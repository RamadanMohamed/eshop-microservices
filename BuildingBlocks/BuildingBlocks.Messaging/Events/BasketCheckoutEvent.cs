
namespace BuildingBlocks.Messaging.Events;

public record class BasketCheckoutEvent : IntegrationEvent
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

    // Discounts chosen at checkout
    public string? CouponCode { get; set; }
    public decimal CouponDiscount { get; set; }
    public int LoyaltyPointsToRedeem { get; set; }

    // Shipping and tax, quoted at checkout
    public string ShippingMethod { get; set; } = string.Empty;
    public decimal ShippingCost { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }

    // Items being purchased (unit price is after discount)
    public List<BasketCheckoutItem> Items { get; set; } = new();
}

public record class BasketCheckoutItem
{
    public Guid ProductId { get; set; } = default;
    public string ProductName { get; set; } = default!;
    public int Quantity { get; set; } = default;
    public decimal Price { get; set; } = default;
}
