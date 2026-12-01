using System.Net;

namespace Basket.Api.Clients
{
	public record CatalogProduct(Guid Id, string Name, decimal Price, decimal CurrentPrice, bool IsActive);
	internal record GetProductResponse(CatalogProduct Product);

	/// <summary>
	/// Reads prices from Catalog, so the basket never trusts a price sent by the browser.
	/// Retries, timeouts and a circuit breaker come from the standard resilience handler.
	/// </summary>
	public class CatalogClient(HttpClient http)
	{
		public async Task<CatalogProduct?> GetProduct(Guid productId, CancellationToken cancellationToken)
		{
			using var response = await http.GetAsync($"/products/{productId}", cancellationToken);
			if (response.StatusCode == HttpStatusCode.NotFound)
				return null;
			response.EnsureSuccessStatusCode();
			var body = await response.Content.ReadFromJsonAsync<GetProductResponse>(cancellationToken);
			return body?.Product;
		}
	}

	public record ShippingQuoteRequest(string Country, string State, decimal SubTotal, int ItemCount);
	public record ShippingOption(string Code, string Name, decimal Cost, int MinDays, int MaxDays);
	public record ShippingQuoteResponse(List<ShippingOption> Options);

	public class ShippingClient(HttpClient http)
	{
		public async Task<List<ShippingOption>> Quote(ShippingQuoteRequest request, CancellationToken cancellationToken)
		{
			using var response = await http.PostAsJsonAsync("/shipping/quote", request, cancellationToken);
			response.EnsureSuccessStatusCode();
			var body = await response.Content.ReadFromJsonAsync<ShippingQuoteResponse>(cancellationToken);
			return body?.Options ?? [];
		}
	}
}
