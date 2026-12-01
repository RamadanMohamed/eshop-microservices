using Marten.Schema;

namespace Loyalty.Api.Data;

/// <summary>Development seed: starting points for the demo customer used by Shopping.Web.</summary>
public class LoyaltyInitialData : IInitialData
{
	private static readonly Guid DemoCustomerId = new("58c49479-ec65-4de2-86e7-033c546291aa");

	public async Task Populate(IDocumentStore store, CancellationToken cancellation)
	{
		await using var session = store.LightweightSession();
		if (await session.LoadAsync<LoyaltyAccount>(DemoCustomerId, cancellation) is not null)
			return;

		session.Store(new LoyaltyAccount { Id = DemoCustomerId, PointsBalance = 500, LifetimePoints = 500 });
		session.Insert(new LoyaltyTransaction
		{
			Id = $"seed:{DemoCustomerId}",
			CustomerId = DemoCustomerId,
			Type = LoyaltyTransactionType.Adjusted,
			Points = 500,
			Description = "Welcome bonus"
		});
		await session.SaveChangesAsync(cancellation);
	}
}
