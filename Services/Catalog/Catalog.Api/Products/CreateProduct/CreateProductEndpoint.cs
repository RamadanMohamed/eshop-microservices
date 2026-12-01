using BuildingBlocks.Security;
using Catalog.Api.Models;

namespace Catalog.Api.Products.CreateProduct
{
	public record CreateProductRequest(string Name,
									   List<string> Category,
									   string Description,
									   string ImageFile,
									   decimal Price,
									   string? Brand = null,
									   List<string>? Images = null,
									   List<ProductVariant>? Variants = null,
									   bool IsActive = true);

	public record CreateProductResponse(Guid id);
	public class CreateProductEndpoint : ICarterModule
	{
		public void AddRoutes(IEndpointRouteBuilder app)
		{
			app.MapPost("/products", async (CreateProductRequest request, ISender sender) =>
			{
				var command = request.Adapt<CreateProductCommand>();
				var result = await sender.Send(command);
				var response = result.Adapt<CreateProductResponse>();
				return Results.Created($"/products/{response.id}", response);
			})
				.RequireAuthorization(EShopPolicies.Admin)
				.WithName("CreateProduct")
				.Produces<CreateProductResponse>(StatusCodes.Status201Created)
				.ProducesProblem(StatusCodes.Status400BadRequest)
				.WithSummary("Create Product")
				.WithDescription("Create Product");
		}
	}
}
