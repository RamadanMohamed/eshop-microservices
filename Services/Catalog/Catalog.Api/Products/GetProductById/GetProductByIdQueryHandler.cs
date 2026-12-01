using BuildingBlocks.CQRS;
using Catalog.Api.Exceptions;
using Catalog.Api.Models;
using Marten;

namespace Catalog.Api.Products.GetProductById
{
	public record GetProductByIdQuery(Guid Id) : IQuery<GetProductByIdResult>;
	public record GetProductByIdResult(Product Product);
	internal class GetProductByIdQueryHandler
		(IQuerySession session)
		: IQueryHandler<GetProductByIdQuery, GetProductByIdResult>
	{
		public async Task<GetProductByIdResult> Handle(GetProductByIdQuery query, CancellationToken cancellationToken)
		{
			var product = await session.LoadAsync<Product>(query.Id, cancellationToken)
				?? throw new ProductNotFoundException(query.Id);
			return new GetProductByIdResult(product);
		}
	}
}
