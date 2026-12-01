using Discount.Grpc.Data;
using Discount.Grpc.Models;
using Microsoft.EntityFrameworkCore;

namespace Discount.Grpc.Services
{
	public record TaxResult(decimal Rate, decimal Amount, string Jurisdiction);

	public class TaxCalculator(DiscountContext db)
	{
		public async Task<TaxResult> Calculate(string country, string? state, decimal taxableAmount, CancellationToken ct)
		{
			// SQLite compares text case-sensitively, so match in memory over the (small) set for the country
			var rates = await db.TaxRates.AsNoTracking().ToListAsync(ct);
			var rate = Find(rates, country, state);
			if (rate is null || taxableAmount <= 0)
				return new TaxResult(0, 0, rate?.Name ?? "No tax");

			var amount = Math.Round(taxableAmount * rate.Rate, 2, MidpointRounding.AwayFromZero);
			return new TaxResult(rate.Rate, amount, rate.Name);
		}

		public static TaxRate? Find(IEnumerable<TaxRate> rates, string country, string? state)
		{
			var forCountry = rates.Where(r => string.Equals(r.Country, country?.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
			return forCountry.FirstOrDefault(r => r.State is not null &&
												  string.Equals(r.State, state?.Trim(), StringComparison.OrdinalIgnoreCase))
				?? forCountry.FirstOrDefault(r => r.State is null);
		}
	}
}
