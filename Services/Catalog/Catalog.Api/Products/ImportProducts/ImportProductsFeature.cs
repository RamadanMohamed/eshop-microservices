using System.Security.Cryptography;
using System.Text;
using BuildingBlocks.CQRS;
using BuildingBlocks.Exceptions;
using BuildingBlocks.Marten.Outbox;
using BuildingBlocks.Messaging.Events;
using BuildingBlocks.Security;
using Catalog.Api.Models;
using Marten;
using Microsoft.Extensions.Options;

namespace Catalog.Api.Products.ImportProducts;

/// <summary>
/// Import (or refresh) every product from the external feed. Safe to run repeatedly: each feed product maps to a
/// fixed id, so a second run updates names, descriptions, images and prices instead of adding duplicates.
/// New products publish ProductCreatedEvent with the feed's stock level, so Inventory opens a stocked record.
/// Staff choices are kept on refresh: visibility, a sale scheduled by hand, and ratings from the Review service.
/// </summary>
public record ImportProductsCommand : ICommand<ImportProductsResult>;

public record ImportProductsResult(int Created, int Updated, int Unchanged, int Total);

public class ImportProductsHandler(
	IDocumentSession session,
	IProductFeedClient feed,
	IOptions<ProductFeedOptions> options,
	ILogger<ImportProductsHandler> logger) : ICommandHandler<ImportProductsCommand, ImportProductsResult>
{
	public const string Source = "dummyjson";

	public async Task<ImportProductsResult> Handle(ImportProductsCommand command, CancellationToken cancellationToken)
	{
		IReadOnlyList<FeedProduct> items;
		try
		{
			items = await feed.GetAllProducts(cancellationToken);
		}
		catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
		{
			logger.LogError(ex, "Could not read the product feed");
			throw new BadRequestException($"Could not reach the product feed: {ex.Message}");
		}

		var ids = items.Select(i => ProductId(i.Id)).ToList();
		var existing = (await session.LoadManyAsync<Product>(cancellationToken, ids)).ToDictionary(p => p.Id);
		var now = DateTime.UtcNow;
		int created = 0, updated = 0, unchanged = 0;

		foreach (var item in items.Where(i => i.Price > 0 && !string.IsNullOrWhiteSpace(i.Title)))
		{
			var id = ProductId(item.Id);
			var images = (item.Images ?? []).Where(u => !string.IsNullOrWhiteSpace(u)).ToList();
			var mainImage = item.Thumbnail ?? images.FirstOrDefault();
			if (mainImage is null)
				continue;

			var price = Math.Round(item.Price, 2);
			decimal? salePrice = item.DiscountPercentage >= options.Value.MinimumSaleDiscountPercent
				? Math.Round(price * (decimal)(1 - item.DiscountPercentage / 100), 2)
				: null;

			if (!existing.TryGetValue(id, out var product))
			{
				product = new Product
				{
					Id = id,
					ExternalRef = $"{Source}:{item.Id}",
					IsActive = true,
					SalePrice = salePrice,
					CreatedAt = now
				};
				Apply(product, item, price, mainImage, images);
				product.RefreshPrice(now);
				session.Store(product);
				session.PublishToOutbox(new ProductCreatedEvent
				{
					ProductId = product.Id,
					Name = product.Name,
					Price = product.Price,
					InitialStock = Math.Max(0, item.Stock)
				});
				created++;
				continue;
			}

			var before = (product.Name, product.Description, product.Brand, product.Price, product.ImageFile,
				string.Join('|', product.Category) + "|" + product.Department, string.Join('|', product.Images));
			var oldPrice = product.CurrentPrice;
			Apply(product, item, price, mainImage, images);

			// A sale staff scheduled by hand (with dates) wins over the feed's discount
			if (product.SaleStartsAt is null && product.SaleEndsAt is null)
				product.SalePrice = salePrice;

			product.RefreshPrice(now);
			var after = (product.Name, product.Description, product.Brand, product.Price, product.ImageFile,
				string.Join('|', product.Category) + "|" + product.Department, string.Join('|', product.Images));

			if (before == after && oldPrice == product.CurrentPrice)
			{
				unchanged++;
				continue;
			}

			product.UpdatedAt = now;
			session.Update(product);
			session.PublishToOutbox(new ProductUpdatedEvent
			{
				ProductId = product.Id,
				Name = product.Name,
				CurrentPrice = product.CurrentPrice
			});
			updated++;
		}

		await session.SaveChangesAsync(cancellationToken);
		logger.LogInformation("Product import from {Source}: {Created} created, {Updated} updated, {Unchanged} unchanged",
			Source, created, updated, unchanged);
		return new ImportProductsResult(created, updated, unchanged, created + updated + unchanged);
	}

	private static void Apply(Product product, FeedProduct item, decimal price, string mainImage, List<string> images)
	{
		product.Name = Truncate(item.Title.Trim(), 150);
		product.Description = item.Description?.Trim() ?? string.Empty;
		product.Brand = string.IsNullOrWhiteSpace(item.Brand) ? null : item.Brand.Trim();
		product.Category = [CategoryTaxonomy.Normalize(item.Category)];
		CategoryTaxonomy.Apply(product);
		product.Price = price;
		product.ImageFile = mainImage;
		product.Images = images.Count > 0 ? images : [mainImage];
	}

	/// <summary>Stable id per feed product, so re-imports update instead of duplicating.</summary>
	public static Guid ProductId(int feedId)
	{
		var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{Source}:product:{feedId}"));
		return new Guid(hash.AsSpan(0, 16));
	}

	private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}

public class ImportProductsEndpoint : ICarterModule
{
	public void AddRoutes(IEndpointRouteBuilder app)
	{
		app.MapPost("/products/import", async (ISender sender) => Results.Ok(await sender.Send(new ImportProductsCommand())))
			.RequireAuthorization(EShopPolicies.Admin)
			.WithName("ImportProducts")
			.Produces<ImportProductsResult>()
			.ProducesProblem(StatusCodes.Status400BadRequest)
			.WithSummary("Import or refresh products from the external product feed (DummyJSON)");
	}
}

/// <summary>Runs the import once at startup when enabled and nothing has been imported yet.</summary>
public class ProductFeedStartupImport(
	IServiceScopeFactory scopes,
	IOptions<ProductFeedOptions> options,
	ILogger<ProductFeedStartupImport> logger) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		if (!options.Value.ImportOnStartup)
			return;

		// Give Marten's seed data and schema setup a moment, and retry a few times if the feed is unreachable
		for (var attempt = 1; attempt <= 5 && !stoppingToken.IsCancellationRequested; attempt++)
		{
			await Task.Delay(TimeSpan.FromSeconds(attempt == 1 ? 5 : 30), stoppingToken);
			try
			{
				await using var scope = scopes.CreateAsyncScope();
				var query = scope.ServiceProvider.GetRequiredService<IQuerySession>();
				if (await query.Query<Product>().AnyAsync(p => p.ExternalRef != null, stoppingToken))
				{
					logger.LogInformation("Products were already imported; skipping the startup import");
					return;
				}

				var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ImportProductsCommand(), stoppingToken);
				logger.LogInformation("Startup product import done: {Created} products added", result.Created);
				return;
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				logger.LogWarning(ex, "Startup product import failed (attempt {Attempt} of 5)", attempt);
			}
		}
	}
}
