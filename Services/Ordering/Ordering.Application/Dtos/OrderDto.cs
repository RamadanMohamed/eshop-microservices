
using Ordering.Domain.Enums;

namespace Ordering.Application.Dtos;

public record OrderDto(Guid Id,
					   Guid CustomerId,
					   string OrderName,
					   AddressDto ShippingAddress,
					   AddressDto BillingAddress,
					   PaymentDto Payment,
					   OrderStatus Status,
					   List<OrderItemDto> OrderItems,
					   // Discounts (inputs when creating an order)
					   string? CouponCode = null,
					   decimal CouponDiscount = 0,
					   int LoyaltyPointsToRedeem = 0,
					   // Shipping and tax (inputs when creating an order from a checkout)
					   string? ShippingMethod = null,
					   decimal ShippingCost = 0,
					   decimal TaxRate = 0,
					   decimal TaxAmount = 0,
					   // Read-only values (ignored on create/update)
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
					   string? CancellationReason = null);
