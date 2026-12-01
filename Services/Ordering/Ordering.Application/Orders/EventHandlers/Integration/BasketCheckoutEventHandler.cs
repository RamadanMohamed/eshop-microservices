
using BuildingBlocks.Messaging.Events;
using MassTransit;
using MediatR;
using Microsoft.Extensions.Logging;
using Ordering.Application.Data;
using Ordering.Application.Dtos;
using Ordering.Application.Orders.Commands.CreateOrder;
using Ordering.Domain.Models;
using Ordering.Domain.ValueObjects;

namespace Ordering.Application.Orders.EventHandlers.Integration;

public class BasketCheckoutEventHandler(ISender sender,
										IApplicationDbContext dbContext,
										ILogger<BasketCheckoutEventHandler> logger)
	: IConsumer<BasketCheckoutEvent>
{
	public async Task Consume(ConsumeContext<BasketCheckoutEvent> context)
	{
		logger.LogInformation("Integration Event handled: {IntegrationEvent}",
							  context.Message.GetType().Name);

		await EnsureCustomerExists(context.Message, context.CancellationToken);
		await EnsureProductsExist(context.Message.Items, context.CancellationToken);

		var command = MapToCreateOrderCommand(context.Message);
		await sender.Send(command, context.CancellationToken);
	}

	// Orders reference the local Customers table: first order of a newly registered user creates the row
	private async Task EnsureCustomerExists(BasketCheckoutEvent message, CancellationToken cancellationToken)
	{
		var customerId = CoustomerId.Of(message.CustomerId);
		if (await dbContext.Customers.FindAsync([customerId], cancellationToken) is not null)
			return;

		var name = $"{message.FirstName} {message.LastName}".Trim();
		dbContext.Customers.Add(Customer.Create(customerId,
			string.IsNullOrWhiteSpace(name) ? message.UserName : name,
			string.IsNullOrWhiteSpace(message.EmailAddress) ? $"{message.UserName}@unknown.local" : message.EmailAddress));
		await dbContext.SaveChangesAsync(cancellationToken);
	}

	// Order items reference the local Products table, so any catalog product
	// that Ordering hasn't seen yet must be added before the order is saved.
	private async Task EnsureProductsExist(IEnumerable<BasketCheckoutItem> items, CancellationToken cancellationToken)
	{
		var added = false;
		foreach (var item in items.DistinctBy(i => i.ProductId))
		{
			var productId = ProductId.Of(item.ProductId);
			var existing = await dbContext.Products.FindAsync([productId], cancellationToken);
			if (existing is not null)
				continue;

			dbContext.Products.Add(Product.Create(productId, item.ProductName, item.Price));
			added = true;
		}

		if (added)
			await dbContext.SaveChangesAsync(cancellationToken);
	}

	private CreateOrderCommand MapToCreateOrderCommand(BasketCheckoutEvent message)
	{
		var addressDto = new AddressDto(message.FirstName,
										message.LastName,
										message.EmailAddress,
										message.AddressLine,
										message.Country,
										message.State,
										message.ZipCode);

		var paymentDto = new PaymentDto(message.CardName,
										message.CardNumber,
										message.Expiration,
										message.CVV,
										message.PaymentMethod);
		var orderId = Guid.NewGuid();

		var orderItems = message.Items
			.Select(item => new OrderItemDto(orderId,
											 item.ProductId,
											 item.Quantity,
											 item.Price))
			.ToList();

		var orderDto = new OrderDto(
			Id: orderId,
			CustomerId: message.CustomerId,
			OrderName: message.UserName,
			ShippingAddress: addressDto,
			BillingAddress: addressDto,
			Payment: paymentDto,
			Status: Ordering.Domain.Enums.OrderStatus.Pending,
			OrderItems: orderItems,
			CouponCode: message.CouponCode,
			CouponDiscount: message.CouponDiscount,
			LoyaltyPointsToRedeem: message.LoyaltyPointsToRedeem,
			ShippingMethod: message.ShippingMethod,
			ShippingCost: message.ShippingCost,
			TaxRate: message.TaxRate,
			TaxAmount: message.TaxAmount);

		return new CreateOrderCommand(orderDto);
	}
}
