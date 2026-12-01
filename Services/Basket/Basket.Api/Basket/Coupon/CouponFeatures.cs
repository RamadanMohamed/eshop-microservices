using Basket.Api.Data;
using Basket.Api.Models;
using BuildingBlocks.CQRS;
using BuildingBlocks.Exceptions;
using Carter;
using FluentValidation;
using MediatR;

namespace Basket.Api.Basket.Coupon
{
	// ── Apply a coupon code to the basket ───────────────────────────────────
	public record ApplyCouponCommand(string UserName, string Code) : ICommand<ApplyCouponResult>;
	public record ApplyCouponResult(ShoppingCart Cart, string Message);

	public class ApplyCouponCommandValidator : AbstractValidator<ApplyCouponCommand>
	{
		public ApplyCouponCommandValidator()
		{
			RuleFor(x => x.UserName).NotEmpty();
			RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
		}
	}

	public class ApplyCouponCommandHandler(IBasketRepository repository, CouponCodeValidator coupons,
										   BuildingBlocks.Security.ICurrentUser currentUser)
		: ICommandHandler<ApplyCouponCommand, ApplyCouponResult>
	{
		public async Task<ApplyCouponResult> Handle(ApplyCouponCommand command, CancellationToken cancellationToken)
		{
			currentUser.EnsureCanAccess(command.UserName);
			var cart = await repository.GetBasket(command.UserName, cancellationToken);
			if (cart.Items.Count == 0)
				throw new BadRequestException("Add items to the basket before applying a coupon code.");

			var check = await coupons.Check(command.Code, cart.SubTotal, cancellationToken);
			if (!check.IsValid)
				throw new BadRequestException(check.Message);

			cart.ApplyCoupon(check.Code, check.DiscountAmount);
			await repository.StoreBasket(cart, cancellationToken);
			return new ApplyCouponResult(cart, check.Message);
		}
	}

	// ── Remove the coupon code ──────────────────────────────────────────────
	public record RemoveCouponCommand(string UserName) : ICommand<RemoveCouponResult>;
	public record RemoveCouponResult(ShoppingCart Cart);

	public class RemoveCouponCommandHandler(IBasketRepository repository, BuildingBlocks.Security.ICurrentUser currentUser)
		: ICommandHandler<RemoveCouponCommand, RemoveCouponResult>
	{
		public async Task<RemoveCouponResult> Handle(RemoveCouponCommand command, CancellationToken cancellationToken)
		{
			currentUser.EnsureCanAccess(command.UserName);
			var cart = await repository.GetBasket(command.UserName, cancellationToken);
			cart.RemoveCoupon();
			await repository.StoreBasket(cart, cancellationToken);
			return new RemoveCouponResult(cart);
		}
	}

	// ── Endpoints ───────────────────────────────────────────────────────────
	public record ApplyCouponRequest(string Code);

	public class CouponEndpoints : ICarterModule
	{
		public void AddRoutes(IEndpointRouteBuilder app)
		{
			app.MapPost("/basket/{userName}/coupon", async (string userName, ApplyCouponRequest request, ISender sender) =>
					Results.Ok(await sender.Send(new ApplyCouponCommand(userName, request.Code))))
				.WithName("ApplyCoupon")
				.ProducesProblem(StatusCodes.Status400BadRequest)
				.WithSummary("Apply a coupon code to the basket");

			app.MapDelete("/basket/{userName}/coupon", async (string userName, ISender sender) =>
					Results.Ok(await sender.Send(new RemoveCouponCommand(userName))))
				.WithName("RemoveCoupon")
				.WithSummary("Remove the coupon code from the basket");
		}
	}
}
