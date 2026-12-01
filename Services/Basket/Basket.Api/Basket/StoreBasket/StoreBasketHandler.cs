using Basket.Api.Basket.Coupon;
using Basket.Api.Clients;
using Basket.Api.Data;
using Basket.Api.Models;
using BuildingBlocks.CQRS;
using BuildingBlocks.Exceptions;
using BuildingBlocks.Security;
using Discount.Grpc;
using FluentValidation;

namespace Basket.Api.Basket.StoreBasket
{
	public record StoreBasketCommand(ShoppingCart Cart) : ICommand<StoreBasketResult>;

	public record StoreBasketResult(string UserName);

	public class StoreBasketCommandValidator : AbstractValidator<StoreBasketCommand>
	{
        public StoreBasketCommandValidator()
        {
			RuleFor(x => x.Cart).NotNull().WithMessage("Cart Can not Be Null");
			RuleFor(x => x.Cart.UserName).NotEmpty().WithMessage("UserName is required")
				.When(x => x.Cart is not null);
			RuleForEach(x => x.Cart.Items).ChildRules(item =>
			{
				item.RuleFor(i => i.ProductId).NotEmpty();
				item.RuleFor(i => i.Quantity).InclusiveBetween(1, 100);
			}).When(x => x.Cart is not null);
        }
    }
	public class StoreBasketCommandHandler(IBasketRepository basketRepository,
										   DiscountProtoService.DiscountProtoServiceClient discountProto,
										   CouponCodeValidator coupons,
										   CatalogClient catalog,
										   ICurrentUser currentUser)
		: ICommandHandler<StoreBasketCommand, StoreBasketResult>
	{
		public async Task<StoreBasketResult> Handle(StoreBasketCommand command, CancellationToken cancellationToken)
		{
			currentUser.EnsureCanAccess(command.Cart.UserName);

			MergeDuplicateLines(command.Cart);
			await ApplyCatalogPrices(command.Cart, cancellationToken);
			await DeductDiscount(command.Cart, cancellationToken);
			await RefreshCoupon(command.Cart, cancellationToken);
			await basketRepository.StoreBasket(command.Cart, cancellationToken);
			return new StoreBasketResult(command.Cart.UserName);
		}

		// Same product + colour added twice becomes one line
		private static void MergeDuplicateLines(ShoppingCart cart)
		{
			cart.Items = cart.Items
				.GroupBy(i => new { i.ProductId, i.Color })
				.Select(g =>
				{
					var first = g.First();
					first.Quantity = Math.Min(100, g.Sum(i => i.Quantity));
					return first;
				})
				.ToList();
		}

		// Prices and names always come from Catalog (sale prices included), never from the caller
		private async Task ApplyCatalogPrices(ShoppingCart cart, CancellationToken cancellationToken)
		{
			foreach (var item in cart.Items)
			{
				var product = await catalog.GetProduct(item.ProductId, cancellationToken);
				if (product is null || !product.IsActive)
					throw new BadRequestException($"Product {item.ProductName} ({item.ProductId}) is no longer available.");

				item.ProductName = product.Name;
				item.Price = product.CurrentPrice;
			}
		}

		// The basket changed, so the coupon's amount (or eligibility) may have too
		private async Task RefreshCoupon(ShoppingCart cart, CancellationToken cancellationToken)
		{
			if (string.IsNullOrWhiteSpace(cart.CouponCode))
			{
				cart.RemoveCoupon();
				return;
			}

			var check = await coupons.Check(cart.CouponCode, cart.SubTotal, cancellationToken);
			if (check.IsValid)
				cart.ApplyCoupon(check.Code, check.DiscountAmount);
			else
				cart.RemoveCoupon();
		}

		private async Task DeductDiscount(ShoppingCart cart, CancellationToken cancellationToken)
		{
			foreach (var item in cart.Items)
			{
				var coupon = await discountProto.GetDiscountAsync(new GetDiscountRequest
				{
					ProductName = item.ProductName
				}, cancellationToken: cancellationToken);
				// Overwrite (not subtract) so storing the same basket again is idempotent,
				// and never let the discount exceed the item's price.
				item.Discount = Math.Clamp((decimal)coupon.Amount, 0m, item.Price);
			}
		}
	}
}
