using BuildingBlocks.CQRS;
using Catalog.Api.Models;
using Marten;

namespace Catalog.Api.Products;

public enum ProductSort
{
	Relevance,
	Name,
	PriceAsc,
	PriceDesc,
	Rating,
	Newest
}

// ── Category tree with product counts (shop menu, home page and filter sidebar) ──
public record CategoryCount(string Name, int ProductCount);

/// <param name="ImageFile">A product image to represent the department (e.g. on the home page).</param>
public record DepartmentCount(string Name, string Icon, int ProductCount, string? ImageFile, IEnumerable<CategoryCount> Categories);

/// <summary>Department → category tree of active products. Brands are limited to the given department/category.</summary>
public record GetCategoriesQuery(string? Department = null, string? Category = null) : IQuery<GetCategoriesResult>;
public record GetCategoriesResult(IEnumerable<DepartmentCount> Departments, IEnumerable<CategoryCount> Categories, IEnumerable<string> Brands);

internal class GetCategoriesQueryHandler(IQuerySession session) : IQueryHandler<GetCategoriesQuery, GetCategoriesResult>
{
	public async Task<GetCategoriesResult> Handle(GetCategoriesQuery query, CancellationToken cancellationToken)
	{
		var active = await session.Query<Product>()
			.Where(p => p.IsActive)
			.Select(p => new { p.Department, p.Category, p.Brand, p.ImageFile, p.ReviewCount })
			.ToListAsync(cancellationToken);

		var departments = active
			.GroupBy(p => p.Department)
			.Select(d =>
			{
				var definition = CategoryTaxonomy.Departments.FirstOrDefault(x => x.Name == d.Key);
				var categories = d.SelectMany(p => p.Category)
					.GroupBy(c => c)
					.Select(g => new CategoryCount(g.Key, g.Count()))
					// Keep the taxonomy's order; extra categories after it, alphabetically
					.OrderBy(c => definition is null ? int.MaxValue : IndexOf(definition.Categories, c.Name))
					.ThenBy(c => c.Name)
					.ToList();
				var image = d.OrderByDescending(p => p.ReviewCount).Select(p => p.ImageFile).FirstOrDefault();
				return new DepartmentCount(d.Key, definition?.Icon ?? "other", d.Count(), image, categories);
			})
			.OrderBy(d => CategoryTaxonomy.Order(d.Name))
			.ThenBy(d => d.Name)
			.ToList();

		var scoped = active.AsEnumerable();
		if (!string.IsNullOrWhiteSpace(query.Category))
			scoped = scoped.Where(p => p.Category.Contains(query.Category, StringComparer.OrdinalIgnoreCase));
		else if (!string.IsNullOrWhiteSpace(query.Department))
			scoped = scoped.Where(p => string.Equals(p.Department, query.Department, StringComparison.OrdinalIgnoreCase));

		var brands = scoped.Select(p => p.Brand)
			.Where(b => !string.IsNullOrWhiteSpace(b))
			.Select(b => b!)
			.Distinct()
			.OrderBy(b => b)
			.ToList();

		var flat = departments.SelectMany(d => d.Categories).ToList();
		return new GetCategoriesResult(departments, flat, brands);
	}

	private static int IndexOf(IReadOnlyList<string> list, string value)
	{
		for (var i = 0; i < list.Count; i++)
			if (list[i] == value) return i;
		return int.MaxValue;
	}
}

public class GetCategoriesEndpoint : ICarterModule
{
	public void AddRoutes(IEndpointRouteBuilder app)
	{
		app.MapGet("/categories", async (string? department, string? category, ISender sender) =>
				Results.Ok(await sender.Send(new GetCategoriesQuery(department, category))))
			.AllowAnonymous()
			.WithName("GetCategories")
			.WithSummary("Department → category tree of active products, and brands (optionally within ?department= or ?category=)");
	}
}
