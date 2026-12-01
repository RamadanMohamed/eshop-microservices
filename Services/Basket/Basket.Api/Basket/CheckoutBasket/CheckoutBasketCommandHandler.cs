using Basket.Api.Basket.Dtos;
using Basket.Api.Data;
using BuildingBlocks.CQRS;
using BuildingBlocks.Marten.Outbox;
using BuildingBlocks.Messaging.Events;
using BuildingBlocks.Security;
using FluentValidation;
using Mapster;

namespace Basket.API.Basket.CheckoutBasket;

public record CheckoutBasketCommand(BasketCheckoutDto BasketCheckoutDto)
	: ICommand<CheckoutBasketResult>;
public record CheckoutBasketResult(bool IsSuccess, decimal Total = 0);

public class CheckoutBasketCommandValidator
	: AbstractValidator<CheckoutBasketCommand>
{
	public CheckoutBasketCommandValidator()
	{
		RuleFor(x => x.BasketCheckoutDto).NotNull().WithMessage("BasketCheckoutDto can't be null");
		When(x => x.BasketCheckoutDto is not null, () =>
		{
			RuleFor(x => x.BasketCheckoutDto.UserName).NotEmpty().WithMessage("UserName is required");
			RuleFor(x => x.BasketCheckoutDto.LoyaltyPointsToRedeem).GreaterThanOrEqualTo(0);
			RuleFor(x => x.BasketCheckoutDto.FirstName).NotEmpty().MaximumLength(50);
			RuleFor(x => x.BasketCheckoutDto.LastName).NotEmpty().MaximumLength(50);
			RuleFor(x => x.BasketCheckoutDto.EmailAddress).NotEmpty().EmailAddress();
			RuleFor(x => x.BasketCheckoutDto.AddressLine).NotEmpty().MaximumLength(180);
			RuleFor(x => x.BasketCheckoutDto.Country).NotEmpty();
			RuleFor(x => x.BasketCheckoutDto.State).NotEmpty();
			RuleFor(x => x.BasketCheckoutDto.ZipCode).NotEmpty().MaximumLength(5);
			RuleFor(x => x.BasketCheckoutDto.CardName).NotEmpty();
			RuleFor(x => x.BasketCheckoutDto.CardNumber).NotEmpty().Matches(@"^[\d ]{12,23}$")
				.WithMessage("Card number must be 12-19 digits");
			RuleFor(x => x.BasketCheckoutDto.CVV).NotEmpty().Matches(@"^\d{3}$").WithMessage("CVV must be 3 digits");
		});
	}
}

public class CheckoutBasketCommandHandler
	(IBasketRepository repository, CheckoutCalculator calculator, ICurrentUser currentUser)
	: ICommandHandler<CheckoutBasketCommand, CheckoutBasketResult>
{
	public async Task<CheckoutBasketResult> Handle(CheckoutBasketCommand command, CancellationToken cancellationToken)
	{
		// 1. Load the basket, price shipping and tax for the address
		// 2. Delete the basket AND save the checkout event to the outbox in one transaction
		// 3. The outbox publisher sends it to RabbitMQ in the background
		//    (a broker outage can't lose the order or leave the basket half checked out)

		var dto = command.BasketCheckoutDto;
		currentUser.EnsureCanAccess(dto.UserName);

		// The order belongs to the signed-in customer, whatever the request says
		if (!currentUser.IsAdmin)
			dto.CustomerId = currentUser.UserId;

		var basket = await repository.GetBasket(dto.UserName, cancellationToken);
		if (basket == null || basket.Items.Count == 0)
		{
			return new CheckoutBasketResult(false);
		}

		var totals = await calculator.Calculate(basket, dto.Country, dto.State, dto.ShippingMethod, cancellationToken);

		var eventMessage = dto.Adapt<BasketCheckoutEvent>();
		eventMessage.TotalPrice = totals.Total;
		eventMessage.CouponCode = basket.CouponCode;
		eventMessage.CouponDiscount = basket.CouponDiscount;
		eventMessage.LoyaltyPointsToRedeem = dto.LoyaltyPointsToRedeem;
		eventMessage.ShippingMethod = totals.Shipping.Code;
		eventMessage.ShippingCost = totals.Shipping.Cost;
		eventMessage.TaxRate = totals.TaxRate;
		eventMessage.TaxAmount = totals.TaxAmount;
		eventMessage.Items = basket.Items
			.Select(item => new BasketCheckoutItem
			{
				ProductId = item.ProductId,
				ProductName = item.ProductName,
				Quantity = item.Quantity,
				Price = item.Price - item.Discount
			})
			.ToList();

		await repository.CheckoutBasket(dto.UserName, OutboxMessage.From(eventMessage), cancellationToken);

		return new CheckoutBasketResult(true, totals.Total);
	}
}
