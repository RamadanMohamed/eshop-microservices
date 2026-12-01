using BuildingBlocks.Pagination;
using BuildingBlocks.Security;
using Carter;
using MediatR;
using Ordering.Application.Orders.Queries.GetOrderById;
using Ordering.Application.Returns;
using Ordering.Domain.Models;

namespace Ordering.Api.EndPoints;

public record RequestReturnRequest(List<ReturnLine> Items, string Reason);
public record RejectReturnRequest(string Reason);

public class Returns : ICarterModule
{
	public void AddRoutes(IEndpointRouteBuilder app)
	{
		// Customer side (own orders only)
		app.MapPost("/orders/{orderId:guid}/returns", async (Guid orderId, RequestReturnRequest request, ISender sender, ICurrentUser user) =>
			{
				var order = await sender.Send(new GetOrderByIdQuery(orderId));
				user.EnsureCanAccess(order.Order.CustomerId);
				var result = await sender.Send(new RequestReturnCommand(orderId, request.Items, request.Reason));
				return Results.Created($"/returns/{result.ReturnId}", result);
			})
			.WithTags("Returns")
			.WithName("RequestReturn")
			.ProducesProblem(StatusCodes.Status400BadRequest)
			.WithSummary("Ask to return items from a delivered order (within 30 days)");

		app.MapGet("/orders/{orderId:guid}/returns", async (Guid orderId, ISender sender, ICurrentUser user) =>
			{
				var order = await sender.Send(new GetOrderByIdQuery(orderId));
				user.EnsureCanAccess(order.Order.CustomerId);
				return Results.Ok(await sender.Send(new GetReturnsByOrderQuery(orderId)));
			})
			.WithTags("Returns")
			.WithName("GetReturnsByOrder");

		var group = app.MapGroup("/returns").WithTags("Returns");

		group.MapGet("/customer/{customerId:guid}", async (Guid customerId, ISender sender, ICurrentUser user) =>
			{
				user.EnsureCanAccess(customerId);
				return Results.Ok(await sender.Send(new GetReturnsByCustomerQuery(customerId)));
			})
			.WithName("GetReturnsByCustomer");

		group.MapGet("/{returnId:guid}", async (Guid returnId, ISender sender, ICurrentUser user) =>
			{
				var result = await sender.Send(new GetReturnByIdQuery(returnId));
				user.EnsureCanAccess(result.Return.CustomerId);
				return Results.Ok(result);
			})
			.WithName("GetReturnById")
			.ProducesProblem(StatusCodes.Status404NotFound);

		// Staff side
		group.MapGet("/", async (int? pageIndex, int? pageSize, ReturnStatus? status, ISender sender) =>
				Results.Ok(await sender.Send(new GetReturnsQuery(new PaginationRequest(pageIndex ?? 0, pageSize ?? 10), status))))
			.RequireAuthorization(EShopPolicies.Admin)
			.WithName("GetReturns")
			.WithSummary("All returns, newest first (filter with ?status=Requested)");

		group.MapPost("/{returnId:guid}/approve", async (Guid returnId, ISender sender) =>
				Results.Ok(await sender.Send(new ApproveReturnCommand(returnId))))
			.RequireAuthorization(EShopPolicies.Admin)
			.WithName("ApproveReturn")
			.ProducesProblem(StatusCodes.Status400BadRequest);

		group.MapPost("/{returnId:guid}/reject", async (Guid returnId, RejectReturnRequest request, ISender sender) =>
				Results.Ok(await sender.Send(new RejectReturnCommand(returnId, request.Reason))))
			.RequireAuthorization(EShopPolicies.Admin)
			.WithName("RejectReturn")
			.ProducesProblem(StatusCodes.Status400BadRequest);

		group.MapPost("/{returnId:guid}/complete", async (Guid returnId, ISender sender) =>
				Results.Ok(await sender.Send(new CompleteReturnCommand(returnId))))
			.RequireAuthorization(EShopPolicies.Admin)
			.WithName("CompleteReturn")
			.ProducesProblem(StatusCodes.Status400BadRequest)
			.WithSummary("Goods received: refund the customer, restock, and take back earned points");
	}
}
