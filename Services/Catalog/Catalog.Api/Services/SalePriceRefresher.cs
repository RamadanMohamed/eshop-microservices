using BuildingBlocks.Marten.Outbox;
using BuildingBlocks.Messaging.Events;
using Catalog.Api.Models;
using Marten;

namespace Catalog.Api.Services;

/// <summary>
/// Starts and ends scheduled sales on time: once a minute, recalculates the stored
/// CurrentPrice of products with a sale and publishes ProductUpdated for those that changed.
/// </summary>
public class SalePriceRefresher(IServiceScopeFactory scopeFactory, ILogger<SalePriceRefresher> logger) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
		do
		{
			try
			{
				await Refresh(stoppingToken);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				logger.LogError(ex, "Sale price refresh failed");
			}
		}
		while (await timer.WaitForNextTickAsync(stoppingToken));
	}

	private async Task Refresh(CancellationToken ct)
	{
		using var scope = scopeFactory.CreateScope();
		var session = scope.ServiceProvider.GetRequiredService<IDocumentSession>();

		// Products with a sale configured, or still flagged as on sale
		var candidates = await session.Query<Product>()
			.Where(p => p.SalePrice != null || p.IsOnSale)
			.ToListAsync(ct);

		var now = DateTime.UtcNow;
		var changed = 0;
		foreach (var product in candidates)
		{
			if (!product.RefreshPrice(now))
				continue;

			product.UpdatedAt = now;
			session.Update(product);
			session.PublishToOutbox(new ProductUpdatedEvent
			{
				ProductId = product.Id,
				Name = product.Name,
				CurrentPrice = product.CurrentPrice
			});
			changed++;
		}

		if (changed > 0)
		{
			await session.SaveChangesAsync(ct);
			logger.LogInformation("Sale prices refreshed for {Count} product(s)", changed);
		}
	}
}
