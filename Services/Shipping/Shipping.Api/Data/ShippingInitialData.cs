using Marten.Schema;

namespace Shipping.Api.Data;

/// <summary>Default delivery options (applied once, in every environment).</summary>
public class ShippingInitialData : IInitialData
{
	public async Task Populate(IDocumentStore store, CancellationToken cancellation)
	{
		await using var session = store.LightweightSession();
		if (await session.Query<ShippingMethod>().AnyAsync(cancellation))
			return;

		session.Store(
			new ShippingMethod
			{
				Id = "STANDARD", Name = "Standard delivery", BaseCost = 5.99m, CostPerItem = 0.50m, FreeOverAmount = 100m,
				MinDays = 3, MaxDays = 7, Countries = ["United States", "Canada"], SortOrder = 1
			},
			new ShippingMethod
			{
				Id = "EXPRESS", Name = "Express delivery", BaseCost = 14.99m, CostPerItem = 1m,
				MinDays = 1, MaxDays = 2, Countries = ["United States", "Canada"], SortOrder = 2
			},
			new ShippingMethod
			{
				Id = "INTERNATIONAL", Name = "International delivery", BaseCost = 24.99m, CostPerItem = 2m, FreeOverAmount = 500m,
				MinDays = 7, MaxDays = 14, Countries = ["UK"], SortOrder = 3
			});
		await session.SaveChangesAsync(cancellation);
	}
}
