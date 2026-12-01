namespace Shopping.Web.Models.Basket;

public class ShoppingCartModel
{
    public string UserName { get; set; } = default!;
    public List<ShoppingCartItemModel> Items { get; set; } = new();

    // Order-level coupon code (the basket service validates it and sets the discount)
    public string? CouponCode { get; set; }
    public decimal CouponDiscount { get; set; }

    public decimal SubTotal => Items.Sum(x => x.UnitPrice * x.Quantity);
    public decimal TotalPrice => Math.Max(0, SubTotal - CouponDiscount);
}

public class ShoppingCartItemModel
{
    public int Quantity { get; set; } = default!;
    public string Color { get; set; } = default!;
    public decimal Price { get; set; } = default!;
    public decimal Discount { get; set; } = default!;
    public decimal UnitPrice => Price - Discount;
    public Guid ProductId { get; set; } = default!;
    public string ProductName { get; set; } = default!;
}

// wrapper classes
public record GetBasketResponse(ShoppingCartModel Cart);

public record StoreBasketRequest(ShoppingCartModel Cart);
public record StoreBasketResponse(string UserName);

public record DeleteBasketResponse(bool IsSuccess);

public record ApplyCouponRequest(string Code);
public record ApplyCouponResponse(ShoppingCartModel Cart, string Message);
public record RemoveCouponResponse(ShoppingCartModel Cart);
