namespace Catalog.Api.Products.ImportProducts;

/// <summary>
/// Settings for the external product feed (section "ProductFeed").
/// The default source is DummyJSON (https://dummyjson.com), a free product catalog API that needs no key.
/// </summary>
public class ProductFeedOptions
{
	public const string Section = "ProductFeed";

	public string BaseUrl { get; set; } = "https://dummyjson.com";

	/// <summary>Import the feed once at startup when no products from it exist yet.</summary>
	public bool ImportOnStartup { get; set; }

	/// <summary>Discounts of at least this percentage become a running sale price; smaller ones are ignored.</summary>
	public double MinimumSaleDiscountPercent { get; set; } = 15;
}

/// <summary>DummyJSON product, only the fields the shop uses.</summary>
public record FeedProduct(
	int Id,
	string Title,
	string? Description,
	string? Category,
	decimal Price,
	double DiscountPercentage,
	int Stock,
	string? Brand,
	string? Sku,
	string? Thumbnail,
	List<string>? Images);

public record FeedPage(List<FeedProduct> Products, int Total, int Skip, int Limit);

/// <summary>Reads products from the feed.</summary>
public interface IProductFeedClient
{
	Task<IReadOnlyList<FeedProduct>> GetAllProducts(CancellationToken cancellationToken);
}

public class DummyJsonProductFeedClient(HttpClient http) : IProductFeedClient
{
	private const int PageSize = 100;

	public async Task<IReadOnlyList<FeedProduct>> GetAllProducts(CancellationToken cancellationToken)
	{
		var all = new List<FeedProduct>();
		var skip = 0;
		while (true)
		{
			var page = await http.GetFromJsonAsync<FeedPage>(
				$"/products?limit={PageSize}&skip={skip}&select=title,description,category,price,discountPercentage,stock,brand,sku,thumbnail,images",
				cancellationToken) ?? throw new InvalidOperationException("The product feed returned an empty response.");

			all.AddRange(page.Products);
			skip += page.Products.Count;
			if (page.Products.Count == 0 || skip >= page.Total)
				return all;
		}
	}
}
