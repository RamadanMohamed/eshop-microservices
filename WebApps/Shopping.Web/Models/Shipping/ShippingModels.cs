namespace Shopping.Web.Models.Shipping;

public enum ShipmentStatus
{
    LabelCreated = 1,
    InTransit = 2,
    OutForDelivery = 3,
    Delivered = 4,
    Exception = 5
}

public record TrackingEventModel(DateTime At, ShipmentStatus Status, string? Location, string Description);

public record ShipmentModel(Guid Id, Guid CustomerId, string Carrier, string TrackingNumber, ShipmentStatus Status,
                            List<TrackingEventModel> Events, DateTime CreatedAt, DateTime? DeliveredAt);

public record ShippingOptionModel(string Code, string Name, decimal Cost, int MinDays, int MaxDays);

public record TrackingUpdateRequest(ShipmentStatus Status, string Description, string? Location);

/// <summary>Totals from the basket's checkout-summary endpoint.</summary>
public record CheckoutTotalsModel(
    decimal SubTotal,
    string? CouponCode,
    decimal CouponDiscount,
    ShippingOptionModel Shipping,
    List<ShippingOptionModel> ShippingOptions,
    decimal TaxRate,
    decimal TaxAmount,
    string TaxJurisdiction,
    decimal Total);
