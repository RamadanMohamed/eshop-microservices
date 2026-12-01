using BuildingBlocks.Security;
using Carter;
using MediatR;
using Ordering.Application.Reports;

namespace Ordering.Api.EndPoints;

/// <summary>Sales reports for the back office (dates in UTC; default: last 30 days).</summary>
public class Reports : ICarterModule
{
	public void AddRoutes(IEndpointRouteBuilder app)
	{
		var group = app.MapGroup("/reports").WithTags("Reports").RequireAuthorization(EShopPolicies.Admin);

		group.MapGet("/sales", async (DateTime? from, DateTime? to, ISender sender) =>
			Results.Ok(await sender.Send(new GetSalesSummaryQuery(from, to))))
			.WithSummary("Revenue, refunds, discounts, tax and orders by status, with a daily series");

		group.MapGet("/top-products", async (DateTime? from, DateTime? to, int? take, ISender sender) =>
			Results.Ok(await sender.Send(new GetTopProductsQuery(from, to, take ?? 10))))
			.WithSummary("Best sellers by revenue, with return rates");

		group.MapGet("/coupons", async (DateTime? from, DateTime? to, ISender sender) =>
			Results.Ok(await sender.Send(new GetCouponUsageQuery(from, to))))
			.WithSummary("Coupon code usage");
	}
}
