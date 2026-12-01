using BuildingBlocks.Security;
using Catalog.Api.Models;

namespace Catalog.Api.Products.UpdateProduct
{
	public record UpdateProductRequest(Guid Id,
									   string Name,
									   List<string> Category,
									   string Description,
									   string ImageFile,
									   decimal Price,
									   string? Brand = null,
									   List<string>? Images = null,
									   List<ProductVariant>? Variants = null,
									   bool IsActive = true);

	public record UpdateProductResponse(bool IsSuccess);
	public class UpdateProductEndPoint : ICarterModule
	{
		public void AddRoutes(IEndpointRouteBuilder app)
		{
			app.MapPut("products", async (UpdateProductRequest request, ISender sender) =>
			{
				var command = request.Adapt<UpdateProductCommand>();
				var result = await sender.Send(command);
				var response = result.Adapt<UpdateProductResponse>();
				return Results.Ok(response);
			})
				.RequireAuthorization(EShopPolicies.Admin)
				.WithName("UpdateProduct")
				.Produces<UpdateProductResponse>(StatusCodes.Status200OK)
				.ProducesProblem(StatusCodes.Status400BadRequest)
				.WithSummary("Update Product")
				.WithDescription("Update Product");
		}
	}
}
