using BuildingBlocks.CQRS;
using Catalog.Api.Models;
using Marten;

namespace Catalog.Api.Products.GetProductByCategory
{
	public record GetProductByCategoryQuery(string Category) : IQuery<GetProductByCategoryResult>;
	public record GetProductByCategoryResult(IEnumerable<Product> Products);
	internal class GetProductByCategoryQueryHandler(IQuerySession session)
		: IQueryHandler<GetProductByCategoryQuery, GetProductByCategoryResult>
	{
		public async Task<GetProductByCategoryResult> Handle(GetProductByCategoryQuery query, CancellationToken cancellationToken)
		{
			var products = await session.Query<Product>()
										.Where(p => p.IsActive && p.Category.Contains(query.Category))
										.OrderBy(p => p.Name)
										.ToListAsync(cancellationToken);

			return new GetProductByCategoryResult(products);
		}
	}
}
