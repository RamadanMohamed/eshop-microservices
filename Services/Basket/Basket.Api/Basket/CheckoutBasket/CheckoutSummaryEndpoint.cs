using Basket.Api.Data;
using BuildingBlocks.Security;
using Carter;

namespace Basket.API.Basket.CheckoutBasket;

/// <summary>Totals the checkout page shows before the order is placed (shipping options, tax, total).</summary>
public class CheckoutSummaryEndpoint : ICarterModule
{
	public void AddRoutes(IEndpointRouteBuilder app)
	{
		app.MapGet("/basket/{userName}/checkout-summary",
				async (string userName, string country, string state, string? shippingMethod,
					   IBasketRepository repository, CheckoutCalculator calculator, ICurrentUser currentUser,
					   CancellationToken cancellationToken) =>
				{
					currentUser.EnsureCanAccess(userName);
					var basket = await repository.GetBasket(userName, cancellationToken);
					return Results.Ok(await calculator.Calculate(basket, country, state, shippingMethod, cancellationToken));
				})
			.WithName("GetCheckoutSummary")
			.ProducesProblem(StatusCodes.Status400BadRequest)
			.WithSummary("Shipping options, tax and total for a delivery address");
	}
}
