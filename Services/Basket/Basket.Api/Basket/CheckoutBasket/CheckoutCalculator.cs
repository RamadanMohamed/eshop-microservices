using Basket.Api.Clients;
using Basket.Api.Models;
using BuildingBlocks.Exceptions;
using Discount.Grpc;

namespace Basket.API.Basket.CheckoutBasket;

public record CheckoutTotals(
	decimal SubTotal,
	string? CouponCode,
	decimal CouponDiscount,
	ShippingOption Shipping,
	IReadOnlyList<ShippingOption> ShippingOptions,
	decimal TaxRate,
	decimal TaxAmount,
	string TaxJurisdiction,
	decimal Total);

/// <summary>
/// Order totals for a delivery address: goods after coupon + shipping + tax.
/// Tax applies to the goods (after coupon), not to shipping. Loyalty points are
/// spent later, against this total, by the Ordering service.
/// </summary>
public class CheckoutCalculator(ShippingClient shipping, DiscountProtoService.DiscountProtoServiceClient discount)
{
	public async Task<CheckoutTotals> Calculate(ShoppingCart cart, string country, string state,
												string? shippingMethod, CancellationToken cancellationToken)
	{
		if (cart.Items.Count == 0)
			throw new BadRequestException("The basket is empty.");

		var options = await shipping.Quote(new ShippingQuoteRequest(country, state, cart.TotalPrice,
			cart.Items.Sum(i => i.Quantity)), cancellationToken);
		if (options.Count == 0)
			throw new BadRequestException($"We don't ship to {state}, {country} yet.");

		var chosen = string.IsNullOrWhiteSpace(shippingMethod)
			? options.OrderBy(o => o.Cost).First()
			: options.FirstOrDefault(o => string.Equals(o.Code, shippingMethod, StringComparison.OrdinalIgnoreCase))
			  ?? throw new BadRequestException($"Shipping method '{shippingMethod}' isn't available for this address.");

		var tax = await discount.CalculateTaxAsync(new CalculateTaxRequest
		{
			Country = country,
			State = state,
			TaxableAmount = (double)cart.TotalPrice
		}, cancellationToken: cancellationToken);

		var taxAmount = Math.Round((decimal)tax.TaxAmount, 2, MidpointRounding.AwayFromZero);
		var total = cart.TotalPrice + chosen.Cost + taxAmount;

		return new CheckoutTotals(cart.SubTotal, cart.CouponCode, cart.CouponDiscount, chosen, options,
			(decimal)tax.Rate, taxAmount, tax.Jurisdiction, total);
	}
}
