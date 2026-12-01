using Basket.Api.Exceptions;
using Basket.Api.Models;
using BuildingBlocks.Marten.Outbox;
using Marten;

namespace Basket.Api.Data
{
	public class BasketRepository(IDocumentSession session) : IBasketRepository
	{
		public async Task<bool> DeleteBasket(string userName, CancellationToken cancellationToken = default)
		{
			session.Delete<ShoppingCart>(userName);
			await session.SaveChangesAsync(cancellationToken);
			return true;
		}

		public async Task<ShoppingCart> GetBasket(string userName, CancellationToken cancellationToken = default)
		{
			var basket = await session.LoadAsync<ShoppingCart>(userName, cancellationToken);
			return basket ?? throw new BasketNotFoundException(userName);
		}

		public async Task CheckoutBasket(string userName, OutboxMessage outboxMessage, CancellationToken cancellationToken = default)
		{
			// Marten's session is a unit of work: both changes commit together or not at all
			session.Delete<ShoppingCart>(userName);
			session.Store(outboxMessage);
			await session.SaveChangesAsync(cancellationToken);
		}

		public async Task<ShoppingCart> StoreBasket(ShoppingCart shoppingCart, CancellationToken cancellationToken = default)
		{
			session.Store(shoppingCart);
			await session.SaveChangesAsync(cancellationToken);
			return shoppingCart;
		}
	}
}
