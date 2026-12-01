namespace Catalog.Api.Models;

/// <summary>
/// The shop's category tree: departments, each with its categories. Every product belongs to one department
/// (stored on the product so it can be filtered on) and one or more categories. Names that come from the product
/// feed or older data ("mens-shirts", "Mens Shirts", "Smart Phone") are mapped to the canonical name here.
/// Categories not listed fall into "Other" so staff can still create anything.
/// </summary>
public static class CategoryTaxonomy
{
	public const string OtherDepartment = "Other";

	public record Department(string Name, string Icon, IReadOnlyList<string> Categories);

	public static readonly IReadOnlyList<Department> Departments =
	[
		new("Electronics", "electronics", ["Smartphones", "Laptops", "Tablets", "Mobile Accessories"]),
		new("Women", "women", ["Tops", "Dresses", "Women's Shoes", "Women's Bags", "Jewellery", "Women's Watches"]),
		new("Men", "men", ["Men's Shirts", "Men's Shoes", "Men's Watches"]),
		new("Beauty", "beauty", ["Makeup", "Fragrances", "Skin Care"]),
		new("Home & Kitchen", "home", ["Furniture", "Home Decoration", "Kitchen Accessories"]),
		new("Groceries", "groceries", ["Groceries"]),
		new("Sports & Outdoors", "sports", ["Sports Accessories", "Sunglasses"]),
		new("Automotive", "automotive", ["Cars", "Motorcycles"])
	];

	// Feed slugs and older names → canonical category
	private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
	{
		["beauty"] = "Makeup",
		["mens-shirts"] = "Men's Shirts", ["mens shirts"] = "Men's Shirts",
		["mens-shoes"] = "Men's Shoes", ["mens shoes"] = "Men's Shoes",
		["mens-watches"] = "Men's Watches", ["mens watches"] = "Men's Watches",
		["womens-dresses"] = "Dresses", ["womens dresses"] = "Dresses",
		["womens-shoes"] = "Women's Shoes", ["womens shoes"] = "Women's Shoes",
		["womens-bags"] = "Women's Bags", ["womens bags"] = "Women's Bags",
		["womens-jewellery"] = "Jewellery", ["womens jewellery"] = "Jewellery",
		["womens-watches"] = "Women's Watches", ["womens watches"] = "Women's Watches",
		["vehicle"] = "Cars",
		["motorcycle"] = "Motorcycles",
		["smart phone"] = "Smartphones", ["smart phones"] = "Smartphones", ["carleto"] = "Smartphones",
		["home-decoration"] = "Home Decoration",
		["kitchen-accessories"] = "Kitchen Accessories",
		["mobile-accessories"] = "Mobile Accessories",
		["skin-care"] = "Skin Care",
		["sports-accessories"] = "Sports Accessories"
	};

	private static readonly Dictionary<string, (string Category, string Department)> Known =
		Departments.SelectMany(d => d.Categories.Select(c => (c, d.Name)))
			.ToDictionary(x => x.c, x => (x.c, x.Name), StringComparer.OrdinalIgnoreCase);

	/// <summary>Canonical category name for a feed slug, an old name or anything staff typed.</summary>
	public static string Normalize(string? category)
	{
		if (string.IsNullOrWhiteSpace(category))
			return "Uncategorized";
		var value = category.Trim();
		if (Aliases.TryGetValue(value, out var alias))
			return alias;
		if (Known.TryGetValue(value, out var known))
			return known.Category;
		// "home-decoration" style slugs that aren't listed: make them readable
		var readable = System.Globalization.CultureInfo.InvariantCulture.TextInfo
			.ToTitleCase(value.Replace('-', ' ').ToLowerInvariant());
		return Known.TryGetValue(readable, out known) ? known.Category : value;
	}

	public static string DepartmentOf(string category) =>
		Known.TryGetValue(category, out var known) ? known.Department : OtherDepartment;

	/// <summary>Normalise a product's categories and set its department from the first known one.</summary>
	public static bool Apply(Product product)
	{
		var categories = product.Category.Select(Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		if (categories.Count == 0)
			categories.Add("Uncategorized");
		var department = categories.Select(DepartmentOf).FirstOrDefault(d => d != OtherDepartment) ?? OtherDepartment;

		var changed = department != product.Department || !categories.SequenceEqual(product.Category);
		product.Category = categories;
		product.Department = department;
		return changed;
	}

	/// <summary>Position of a department in the menu (unknown ones last).</summary>
	public static int Order(string department)
	{
		for (var i = 0; i < Departments.Count; i++)
			if (Departments[i].Name == department) return i;
		return int.MaxValue;
	}
}
