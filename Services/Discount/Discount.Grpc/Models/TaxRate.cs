namespace Discount.Grpc.Models
{
	/// <summary>
	/// Sales tax for a country, optionally narrowed to a state/province.
	/// A state-specific rate wins over the country-wide one (State = null).
	/// </summary>
	public class TaxRate
	{
		public int Id { get; set; }
		public string Country { get; set; } = default!;
		public string? State { get; set; }
		public string Name { get; set; } = string.Empty;

		/// <summary>Fraction, e.g. 0.0725 for 7.25%.</summary>
		public decimal Rate { get; set; }
	}
}
