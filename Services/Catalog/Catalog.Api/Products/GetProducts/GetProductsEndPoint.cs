using BuildingBlocks.Security;
using Catalog.Api.Models;

namespace Catalog.Api.Products.GetProducts
{
	public record GetProductRequest(
		string? Search = null,
		string? Category = null,
		string? Brand = null,
		decimal? MinPrice = null,
		decimal? MaxPrice = null,
		bool? OnSale = null,
		double? MinRating = null,
		ProductSort? Sort = null,
		int? PageNumber = 1,
		int? PageSize = 12,
		bool? IncludeInactive = null,
		string? Department = null);

	public record GetProductResponse(IEnumerable<Product> Products, long TotalCount, int PageNumber, int PageSize, long PageCount);

	public class GetProductsEndPoint : ICarterModule
	{
		public void AddRoutes(IEndpointRouteBuilder app)
		{
			app.MapGet("/products", async ([AsParameters] GetProductRequest request, ISender sender, ICurrentUser user) =>
			{
				var query = new GetProductsQuery(
					request.Search, request.Category, request.Brand, request.MinPrice, request.MaxPrice,
					request.OnSale, request.MinRating, request.Sort ?? ProductSort.Relevance,
					request.PageNumber ?? 1, request.PageSize ?? 12,
					// Only staff can list hidden products
					IncludeInactive: request.IncludeInactive == true && user.IsAdmin,
					Department: request.Department);

				var result = await sender.Send(query);
				return Results.Ok(result.Adapt<GetProductResponse>());
			})
				.AllowAnonymous()
				.WithName("GetProducts")
				.Produces<GetProductResponse>(StatusCodes.Status200OK)
				.WithSummary("Search and browse products")
				.WithDescription("?search=&department=&category=&brand=&minPrice=&maxPrice=&onSale=&minRating=&sort=PriceAsc&pageNumber=&pageSize=");
		}
	}
}
