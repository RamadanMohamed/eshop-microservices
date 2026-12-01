using BuildingBlocks.CQRS;
using Catalog.Api.Models;
using Marten;
using Marten.Pagination;

namespace Catalog.Api.Products.GetProducts
{
	/// <summary>Search and browse: text, category, brand, price range, on-sale, rating, sorting, paging.</summary>
	public record GetProductsQuery(
		string? Search = null,
		string? Category = null,
		string? Brand = null,
		decimal? MinPrice = null,
		decimal? MaxPrice = null,
		bool? OnSale = null,
		double? MinRating = null,
		ProductSort Sort = ProductSort.Relevance,
		int PageNumber = 1,
		int PageSize = 12,
		bool IncludeInactive = false,
		string? Department = null) : IQuery<GetProductsResult>;

	public record GetProductsResult(IEnumerable<Product> Products, long TotalCount, int PageNumber, int PageSize, long PageCount);

	internal class GetProductsQueryHandler(IQuerySession session)
		: IQueryHandler<GetProductsQuery, GetProductsResult>
	{
        public async Task<GetProductsResult> Handle(GetProductsQuery query, CancellationToken cancellationToken)
		{
			IQueryable<Product> products = session.Query<Product>();

			if (!query.IncludeInactive)
				products = products.Where(p => p.IsActive);

			if (!string.IsNullOrWhiteSpace(query.Search))
			{
				var term = query.Search.Trim();
				products = products.Where(p =>
					p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
					p.Description.Contains(term, StringComparison.OrdinalIgnoreCase) ||
					(p.Brand != null && p.Brand.Contains(term, StringComparison.OrdinalIgnoreCase)));
			}

			if (!string.IsNullOrWhiteSpace(query.Department))
				products = products.Where(p => p.Department == query.Department);
			if (!string.IsNullOrWhiteSpace(query.Category))
				products = products.Where(p => p.Category.Contains(query.Category));
			if (!string.IsNullOrWhiteSpace(query.Brand))
				products = products.Where(p => p.Brand == query.Brand);
			if (query.MinPrice is not null)
				products = products.Where(p => p.CurrentPrice >= query.MinPrice);
			if (query.MaxPrice is not null)
				products = products.Where(p => p.CurrentPrice <= query.MaxPrice);
			if (query.OnSale == true)
				products = products.Where(p => p.IsOnSale);
			if (query.MinRating is not null)
				products = products.Where(p => p.AverageRating >= query.MinRating);

			products = query.Sort switch
			{
				ProductSort.Name => products.OrderBy(p => p.Name),
				ProductSort.PriceAsc => products.OrderBy(p => p.CurrentPrice),
				ProductSort.PriceDesc => products.OrderByDescending(p => p.CurrentPrice),
				ProductSort.Rating => products.OrderByDescending(p => p.AverageRating).ThenByDescending(p => p.ReviewCount),
				ProductSort.Newest => products.OrderByDescending(p => p.CreatedAt),
				_ => products.OrderByDescending(p => p.ReviewCount).ThenBy(p => p.Name)
			};

			var pageNumber = Math.Max(1, query.PageNumber);
			var pageSize = Math.Clamp(query.PageSize, 1, 100);
			var page = await products.ToPagedListAsync(pageNumber, pageSize, cancellationToken);

			return new GetProductsResult(page.ToList(), page.TotalItemCount, pageNumber, pageSize, page.PageCount);
		}
	}
}
