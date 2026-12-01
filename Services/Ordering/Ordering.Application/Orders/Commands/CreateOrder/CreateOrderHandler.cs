
using BuildingBlocks.CQRS;
using Ordering.Application.Data;
using Ordering.Application.Dtos;
using Ordering.Domain.Models;
using Ordering.Domain.ValueObjects;

namespace Ordering.Application.Orders.Commands.CreateOrder;

public class CreateOrderHandler(IApplicationDbContext context)
	: ICommandHandler<CreateOrderCommand, CreateOrderResult>
{
	public async Task<CreateOrderResult> Handle(CreateOrderCommand command, CancellationToken cancellationToken)
	{
		var order = CreateNewOrder(command.Order);
		context.Orders.Add(order);
		await context.SaveChangesAsync(cancellationToken);
		return new CreateOrderResult(order.Id.Value);
	}

	private Order CreateNewOrder(OrderDto orderDto)
	{
		var shippingAddress = Address.Of(orderDto.ShippingAddress.FirstName,
										 orderDto.ShippingAddress.LastName,
										 orderDto.ShippingAddress.EmailAddress,
										 orderDto.ShippingAddress.AddressLine,
										 orderDto.ShippingAddress.Country,
										 orderDto.ShippingAddress.State,
										 orderDto.ShippingAddress.ZipCode);

		var billingAddress = Address.Of(orderDto.BillingAddress.FirstName,
										orderDto.BillingAddress.LastName,
										orderDto.BillingAddress.EmailAddress,
										orderDto.BillingAddress.AddressLine,
										orderDto.BillingAddress.Country,
										orderDto.BillingAddress.State,
										orderDto.BillingAddress.ZipCode);

		var payment = Payment.Of(orderDto.Payment.CartName,
				   orderDto.Payment.CartNumber,
				   orderDto.Payment.Expiration,
				   orderDto.Payment.Cvv,
				   orderDto.Payment.PaymentMethod);

		var newOrder = Order.Create(id: OrderId.Of(Guid.NewGuid()),
									customerId: CoustomerId.Of(orderDto.CustomerId),
									orderName: OrderName.Of(orderDto.OrderName),
									shippingAddress: shippingAddress,
									billingAddress: billingAddress,
									payment: payment);

		foreach (var orderItemDto in orderDto.OrderItems)
		{
			newOrder.Add(ProductId.Of(orderItemDto.ProductId),
									  orderItemDto.Quantity,
									  orderItemDto.Price);
		}

		newOrder.ApplyCharges(orderDto.ShippingMethod, orderDto.ShippingCost, orderDto.TaxRate, orderDto.TaxAmount);
		newOrder.ApplyDiscounts(orderDto.CouponCode, orderDto.CouponDiscount, orderDto.LoyaltyPointsToRedeem);

		return newOrder;
	}
}
