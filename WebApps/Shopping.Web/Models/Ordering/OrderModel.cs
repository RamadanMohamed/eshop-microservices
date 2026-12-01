namespace Shopping.Web.Models.Ordering;

public record OrderModel(
    Guid Id,
    Guid CustomerId,
    string OrderName,
    AddressModel ShippingAddress,
    AddressModel BillingAddress,
    PaymentModel Payment,
    OrderStatus Status,
    List<OrderItemModel> OrderItems,
    string? CouponCode = null,
    decimal CouponDiscount = 0,
    int LoyaltyPointsToRedeem = 0,
    string? ShippingMethod = null,
    decimal ShippingCost = 0,
    decimal TaxRate = 0,
    decimal TaxAmount = 0,
    decimal LoyaltyDiscount = 0,
    decimal SubTotal = 0,
    decimal TotalPrice = 0,
    string? PaymentTransactionId = null,
    string? Carrier = null,
    string? TrackingNumber = null,
    DateTime? CreatedAt = null,
    DateTime? PaidAt = null,
    DateTime? ShippedAt = null,
    DateTime? DeliveredAt = null,
    DateTime? CancelledAt = null,
    string? CancellationReason = null)
{
    public bool CanCancel => Status == OrderStatus.Paid;
    public bool CanReturn => Status is OrderStatus.Completed or OrderStatus.PartiallyReturned;
}

public record OrderItemModel(Guid OrderId, Guid ProductId, int Quantity, decimal Price);

public record AddressModel(string FirstName, string LastName, string EmailAddress, string AddressLine, string Country, string State, string ZipCode);

public record PaymentModel(string CardName, string CardNumber, string Expiration, string Cvv, int PaymentMethod);

public enum OrderStatus
{
    Draft = 1,
    Pending = 2,
    Completed = 3,
    Cancelled = 4,
    Paid = 5,
    Shipped = 6,
    PartiallyReturned = 7,
    Returned = 8
}

//wrapper classes
public record GetOrdersResponse(PaginatedResult<OrderModel> Orders);
public record GetOrdersByNameResponse(IEnumerable<OrderModel> Orders);
public record GetOrdersByCustomerResponse(IEnumerable<OrderModel> Orders);
public record GetOrderByIdResponse(OrderModel Order);
public record CancelOrderRequest(string Reason);
public record CancelOrderResponse(bool Accepted);
