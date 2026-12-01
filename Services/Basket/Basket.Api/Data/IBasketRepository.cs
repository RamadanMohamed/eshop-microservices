using Basket.Api.Models;
using BuildingBlocks.Marten.Outbox;

namespace Basket.Api.Data
{
	public interface IBasketRepository
	{
		Task<ShoppingCart> GetBasket(string userName, CancellationToken cancellationToken = default);
		Task<ShoppingCart> StoreBasket(ShoppingCart shoppingCart, CancellationToken cancellationToken = default);
		Task<bool> DeleteBasket(string userName, CancellationToken cancellationToken = default);

		/// <summary>
		/// Deletes the basket and saves the checkout event to the outbox in one transaction.
		/// </summary>
		Task CheckoutBasket(string userName, OutboxMessage outboxMessage, CancellationToken cancellationToken = default);
	}
}
