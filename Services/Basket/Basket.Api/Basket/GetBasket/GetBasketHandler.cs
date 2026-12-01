using Basket.Api.Data;
using Basket.Api.Models;
using BuildingBlocks.CQRS;
using BuildingBlocks.Security;

namespace Basket.Api.Basket.GetBasket
{
	public record GetBasketQuery(string UserName) : IQuery<GetBasketResult>;
	public record GetBasketResult(ShoppingCart Cart);
	public class GetBasketHandler(IBasketRepository basketRepository, ICurrentUser currentUser)
		: IQueryHandler<GetBasketQuery, GetBasketResult>
	{
		public async Task<GetBasketResult> Handle(GetBasketQuery request, CancellationToken cancellationToken)
		{
			currentUser.EnsureCanAccess(request.UserName);
			var basket = await basketRepository.GetBasket(request.UserName, cancellationToken);
			return new GetBasketResult(basket);
		}
	}
}
