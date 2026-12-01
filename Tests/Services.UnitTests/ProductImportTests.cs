using System.Net;
using System.Text;
using Catalog.Api.Models;
using Catalog.Api.Products.ImportProducts;

namespace Services.UnitTests;

public class ProductImportTests
{
	[Fact]
	public void Feed_products_get_a_stable_id_so_reimports_update_instead_of_duplicating()
	{
		Assert.Equal(ImportProductsHandler.ProductId(12), ImportProductsHandler.ProductId(12));
		Assert.NotEqual(ImportProductsHandler.ProductId(12), ImportProductsHandler.ProductId(13));
	}

	[Theory]
	[InlineData("home-decoration", "Home Decoration", "Home & Kitchen")]
	[InlineData("smartphones", "Smartphones", "Electronics")]
	[InlineData("MENS-SHIRTS", "Men's Shirts", "Men")]
	[InlineData("Womens Shoes", "Women's Shoes", "Women")]
	[InlineData("Smart Phone", "Smartphones", "Electronics")]
	[InlineData("Garden Tools", "Garden Tools", "Other")]
	public void Categories_are_normalised_and_placed_in_a_department(string raw, string category, string department)
	{
		var product = new Product { Name = "X", Category = [raw] };

		CategoryTaxonomy.Apply(product);

		Assert.Equal([category], product.Category);
		Assert.Equal(department, product.Department);
	}

	[Fact]
	public void Applying_the_taxonomy_twice_changes_nothing()
	{
		var product = new Product { Name = "X", Category = ["mens-watches"] };
		Assert.True(CategoryTaxonomy.Apply(product));
		Assert.False(CategoryTaxonomy.Apply(product));
	}

	[Fact]
	public async Task Feed_client_reads_every_page()
	{
		var pages = new Queue<string>([
			"""{"products":[{"id":1,"title":"A","price":10,"discountPercentage":0,"stock":5}],"total":2,"skip":0,"limit":1}""",
			"""{"products":[{"id":2,"title":"B","price":20,"discountPercentage":20,"stock":0}],"total":2,"skip":1,"limit":1}"""
		]);
		var http = new HttpClient(new StubHandler(pages)) { BaseAddress = new Uri("https://feed.test") };

		var products = await new DummyJsonProductFeedClient(http).GetAllProducts(CancellationToken.None);

		Assert.Equal([1, 2], products.Select(p => p.Id));
		Assert.Equal(5, products[0].Stock);
	}

	private sealed class StubHandler(Queue<string> responses) : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
			Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
			{
				Content = new StringContent(responses.Dequeue(), Encoding.UTF8, "application/json")
			});
	}
}
