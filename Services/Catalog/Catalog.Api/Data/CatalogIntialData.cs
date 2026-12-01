using Catalog.Api.Models;
using Marten;
using Marten.Schema;

namespace Catalog.Api.Data
{
	/// <summary>Development seed data.</summary>
	public class CatalogIntialData : IInitialData
	{
		public async Task Populate(IDocumentStore store, CancellationToken cancellation)
		{
			await using var session = store.LightweightSession();
			if (await session.Query<Product>().AnyAsync(cancellation))
			{
				return;
			}

			var now = DateTime.UtcNow;
			var products = GetPreConfiguredProducts().ToList();
			products.ForEach(p => p.RefreshPrice(now));
			session.Store<Product>(products);
			await session.SaveChangesAsync(cancellation);
		}

		private static IEnumerable<Product> GetPreConfiguredProducts() => new List<Product>
		{
			new Product
			{
				Id = new Guid("e3a67458-fa31-4aee-93e1-e4dba23bbd27"),
				Name = "BMW",
				Brand = "BMW",
				Description="First Car In This Generation",
				Price = 950.00M,
				Category = new List<string> { "Smart Phone" },
				ImageFile = "product-1.png",
				Images = new List<string> { "product-1.png", "product-2.png" },
				Variants = new List<ProductVariant>
				{
					new() { Sku = "BMW-BLK", Color = "Black" },
					new() { Sku = "BMW-BLU", Color = "Blue", PriceAdjustment = 25 }
				}
			},
			new Product
			{
				Id = new Guid("aabeb0b8-cdad-41cf-9a69-1c311a07d4bf"),
				Name = "Samsung 10",
				Brand = "Samsung",
				Description="First Samsung in the market",
				Price = 800.00M,
				// Running sale for the demo
				SalePrice = 720.00M,
				SaleStartsAt = DateTime.UtcNow.AddDays(-1),
				SaleEndsAt = DateTime.UtcNow.AddDays(30),
				Category = new List<string> { "Carleto" },
				ImageFile = "product-2.png"
			},
		};
	}
}
