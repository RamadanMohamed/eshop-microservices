using BuildingBlocks.Pagination;
using Carter;
using Mapster;
using MediatR;
using Ordering.Application.Dtos;
using Ordering.Application.Orders.Queries.GetOrders;

namespace Ordering.Api.EndPoints;

public record GetOrderResponse(PaginatedResult<OrderDto> Orders);
public class GetOrders : ICarterModule
{
	public void AddRoutes(IEndpointRouteBuilder app)
	{
		app.MapGet("/orders", async([AsParameters] PaginationRequest request, ISender sender) =>
		{
			var result = await sender.Send(new GetOrdersQuery(request));
			var response = result.Adapt<GetOrderResponse>();
			return Results.Ok(response);
		})
			.RequireAuthorization(BuildingBlocks.Security.EShopPolicies.Admin)
			.WithName("GetOrders")
			.Produces<CreateOrderResponse>(StatusCodes.Status200OK)
			.ProducesProblem(StatusCodes.Status400BadRequest)
			.ProducesProblem(StatusCodes.Status404NotFound)
			.WithSummary("Get Orders")
			.WithDescription("Get Orders");
	}
}
