using BuildingBlocks.Security;
using Carter;
using MediatR;
using Ordering.Application.Orders.Commands.Lifecycle;
using Ordering.Application.Orders.Queries.GetOrderById;
using Ordering.Application.Orders.Queries.SearchOrders;
using Ordering.Domain.Enums;

namespace Ordering.Api.EndPoints;

public record CancelOrderRequest(string Reason);
public record ShipOrderRequest(string Carrier, string TrackingNumber);

/// <summary>Order details and fulfilment actions (cancel, ship, deliver).</summary>
public class OrderFulfillment : ICarterModule
{
	public void AddRoutes(IEndpointRouteBuilder app)
	{
		var group = app.MapGroup("/orders/{orderId:guid}").WithTags("Fulfilment");

		group.MapGet("", async (Guid orderId, ISender sender, ICurrentUser user) =>
			{
				var result = await sender.Send(new GetOrderByIdQuery(orderId));
				user.EnsureCanAccess(result.Order.CustomerId);
				return Results.Ok(result);
			})
			.WithName("GetOrderById")
			.ProducesProblem(StatusCodes.Status404NotFound)
			.WithSummary("Order details, including discounts, payment and shipping status");

		group.MapPost("/cancel", async (Guid orderId, CancelOrderRequest request, ISender sender, ICurrentUser user) =>
			{
				var order = await sender.Send(new GetOrderByIdQuery(orderId));
				user.EnsureCanAccess(order.Order.CustomerId);
				return Results.Accepted($"/orders/{orderId}", await sender.Send(new RequestOrderCancellationCommand(orderId, request.Reason)));
			})
			.WithName("CancelOrder")
			.ProducesProblem(StatusCodes.Status400BadRequest)
			.WithSummary("Cancel a paid order before it ships (stock, payment and points are given back)");

		group.MapPost("/ship", async (Guid orderId, ShipOrderRequest request, ISender sender) =>
				Results.Ok(await sender.Send(new ShipOrderCommand(orderId, request.Carrier, request.TrackingNumber))))
			.RequireAuthorization(EShopPolicies.Admin)
			.WithName("ShipOrder")
			.ProducesProblem(StatusCodes.Status400BadRequest)
			.WithSummary("Mark a paid order as shipped");

		group.MapPost("/deliver", async (Guid orderId, ISender sender) =>
				Results.Ok(await sender.Send(new DeliverOrderCommand(orderId))))
			.RequireAuthorization(EShopPolicies.Admin)
			.WithName("DeliverOrder")
			.ProducesProblem(StatusCodes.Status400BadRequest)
			.WithSummary("Mark a shipped order as delivered (loyalty points are awarded)");

		// Staff order list with filters
		app.MapGet("/admin/orders", async (OrderStatus? status, string? search, int? pageIndex, int? pageSize, ISender sender) =>
				Results.Ok(await sender.Send(new SearchOrdersQuery(status, search, pageIndex ?? 0, pageSize ?? 20))))
			.RequireAuthorization(EShopPolicies.Admin)
			.WithTags("Fulfilment")
			.WithName("SearchOrders")
			.WithSummary("Orders for staff, newest first, filtered by status or customer name/email");
	}
}
