using Marten.Schema;

namespace Inventory.Api.Data;

/// <summary>Development seed: stock for the products Catalog seeds.</summary>
public class InventoryInitialData : IInitialData
{
	public async Task Populate(IDocumentStore store, CancellationToken cancellation)
	{
		await using var session = store.LightweightSession();
		if (await session.Query<InventoryItem>().AnyAsync(cancellation))
			return;

		session.Store(
			new InventoryItem { Id = new Guid("e3a67458-fa31-4aee-93e1-e4dba23bbd27"), ProductName = "BMW", OnHand = 50, ReorderLevel = 5 },
			new InventoryItem { Id = new Guid("aabeb0b8-cdad-41cf-9a69-1c311a07d4bf"), ProductName = "Samsung 10", OnHand = 100, ReorderLevel = 10 });
		await session.SaveChangesAsync(cancellation);
	}
}
