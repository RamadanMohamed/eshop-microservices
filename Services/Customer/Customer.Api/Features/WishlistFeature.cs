using BuildingBlocks.Exceptions;
using System.Net;

namespace Customer.Api.Features;

public record CatalogProduct(Guid Id, string Name, decimal CurrentPrice, string ImageFile, bool IsActive);
internal record CatalogProductResponse(CatalogProduct Product);

public class CatalogClient(HttpClient http)
{
	public async Task<CatalogProduct?> GetProduct(Guid productId, CancellationToken ct)
	{
		using var response = await http.GetAsync($"/products/{productId}", ct);
		if (response.StatusCode == HttpStatusCode.NotFound)
			return null;
		response.EnsureSuccessStatusCode();
		return (await response.Content.ReadFromJsonAsync<CatalogProductResponse>(ct))?.Product;
	}
}

public record AddToWishlistCommand(Guid ProductId) : ICommand<Wishlist>;

public class AddToWishlistHandler(IDocumentSession session, ICurrentUser user, CatalogClient catalog)
	: ICommandHandler<AddToWishlistCommand, Wishlist>
{
	private const int MaxItems = 100;

	public async Task<Wishlist> Handle(AddToWishlistCommand command, CancellationToken ct)
	{
		var wishlist = await session.LoadAsync<Wishlist>(user.UserId, ct) ?? new Wishlist { Id = user.UserId };
		if (wishlist.Items.Any(i => i.ProductId == command.ProductId))
			return wishlist;
		if (wishlist.Items.Count >= MaxItems)
			throw new BadRequestException($"Your wishlist is full ({MaxItems} items).");

		var product = await catalog.GetProduct(command.ProductId, ct);
		if (product is null || !product.IsActive)
			throw new NotFoundException("Product", command.ProductId);

		wishlist.Items.Add(new WishlistItem
		{
			ProductId = product.Id,
			ProductName = product.Name,
			Price = product.CurrentPrice,
			ImageFile = product.ImageFile
		});
		session.Store(wishlist);
		await session.SaveChangesAsync(ct);
		return wishlist;
	}
}

public class WishlistEndpoints : ICarterModule
{
	public void AddRoutes(IEndpointRouteBuilder app)
	{
		var group = app.MapGroup("/customers/me/wishlist").WithTags("Wishlist");

		group.MapGet("/", async (IQuerySession session, ICurrentUser user, CancellationToken ct) =>
			Results.Ok(await session.LoadAsync<Wishlist>(user.UserId, ct) ?? new Wishlist { Id = user.UserId }));

		group.MapPost("/{productId:guid}", async (Guid productId, ISender sender) =>
			Results.Ok(await sender.Send(new AddToWishlistCommand(productId))));

		group.MapDelete("/{productId:guid}", async (Guid productId, IDocumentSession session, ICurrentUser user, CancellationToken ct) =>
		{
			var wishlist = await session.LoadAsync<Wishlist>(user.UserId, ct);
			if (wishlist is not null && wishlist.Items.RemoveAll(i => i.ProductId == productId) > 0)
			{
				session.Store(wishlist);
				await session.SaveChangesAsync(ct);
			}
			return Results.Ok(wishlist ?? new Wishlist { Id = user.UserId });
		});
	}
}
