using Catalog.Api.Models;
using Marten;

namespace Catalog.Api.Services;

/// <summary>
/// At startup, brings stored products in line with the category tree: canonical category names and a department.
/// Products saved before departments existed (or under old names such as "Mens Shirts") are fixed once; later runs find nothing to do.
/// </summary>
public class CategoryBackfill(IDocumentStore store, ILogger<CategoryBackfill> logger) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		try
		{
			// Let Marten's schema setup and seed data finish first
			await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);

			await using var session = store.LightweightSession();
			var products = await session.Query<Product>().ToListAsync(stoppingToken);
			var changed = products.Where(CategoryTaxonomy.Apply).ToList();
			if (changed.Count == 0)
				return;

			session.Update<Product>(changed);
			await session.SaveChangesAsync(stoppingToken);
			logger.LogInformation("Categorised {Count} products into departments", changed.Count);
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			logger.LogError(ex, "Category backfill failed");
		}
	}
}
