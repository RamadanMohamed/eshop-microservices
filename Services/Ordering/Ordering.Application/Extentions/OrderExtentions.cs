
using Ordering.Application.Dtos;
using Ordering.Domain.Models;

namespace Ordering.Application.Extentions;

public static class OrderExtentions
{
	public static IEnumerable<OrderDto> ToOrderDtoList(this IEnumerable<Order> orders) =>
		orders.Select(order => order.ToOrderDto());

	public static OrderDto ToOrderDto(this Order order) => new(
		Id: order.Id.Value,
		CustomerId: order.CoustomerId.Value,
		OrderName: order.OrderName.Value,
		ShippingAddress: ToDto(order.ShippingAddress),
		BillingAddress: ToDto(order.BillingAddress),
		Payment: new PaymentDto(order.Payment.CartName!,
								order.Payment.CartNumber,
								order.Payment.Expiration,
								order.Payment.CVV,
								order.Payment.PaymentMethod),
		Status: order.Status,
		OrderItems: order.OrderItems.Select(oi => new OrderItemDto(oi.OrderId.Value,
																   oi.ProductId.Value,
																   oi.Quantity,
																   oi.Price)).ToList(),
		CouponCode: order.CouponCode,
		CouponDiscount: order.CouponDiscount,
		LoyaltyPointsToRedeem: order.LoyaltyPointsRedeemed,
		ShippingMethod: order.ShippingMethod,
		ShippingCost: order.ShippingCost,
		TaxRate: order.TaxRate,
		TaxAmount: order.TaxAmount,
		LoyaltyDiscount: order.LoyaltyDiscount,
		SubTotal: order.SubTotal,
		TotalPrice: order.TotalPrice,
		PaymentTransactionId: order.PaymentTransactionId,
		Carrier: order.Carrier,
		TrackingNumber: order.TrackingNumber,
		CreatedAt: order.CreatedAt,
		PaidAt: order.PaidAt,
		ShippedAt: order.ShippedAt,
		DeliveredAt: order.DeliveredAt,
		CancelledAt: order.CancelledAt,
		CancellationReason: order.CancellationReason);

	public static ReturnRequestDto ToDto(this ReturnRequest request) => new(
		request.Id,
		request.OrderId.Value,
		request.CustomerId.Value,
		request.Reason,
		request.Status,
		request.RefundAmount,
		request.RefundTransactionId,
		request.RejectionReason,
		request.RequestedAt,
		request.ApprovedAt,
		request.CompletedAt,
		request.Items.Select(i => new ReturnItemDto(i.ProductId.Value, i.Quantity, i.UnitRefund)).ToList());

	private static AddressDto ToDto(Domain.ValueObjects.Address address) =>
		new(address.FirstName, address.LastName, address.EmailAddress!, address.AddressLine,
			address.Country, address.State, address.ZipCode);
}
