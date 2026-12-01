using Microsoft.Extensions.Caching.Memory;

namespace Shopping.Web.Services;

/// <summary>
/// The department → category tree for the header menu and home page. Cached briefly, since every page shows it;
/// if Catalog is unreachable the menu is simply empty rather than breaking the page.
/// </summary>
public interface ICategoryMenu
{
    Task<IReadOnlyList<DepartmentModel>> GetDepartments();
}

public class CategoryMenu(ICatalogService catalog, IMemoryCache cache, ILogger<CategoryMenu> logger) : ICategoryMenu
{
    private const string Key = "category-menu";

    public async Task<IReadOnlyList<DepartmentModel>> GetDepartments()
    {
        if (cache.TryGetValue(Key, out IReadOnlyList<DepartmentModel>? cached) && cached is not null)
            return cached;

        try
        {
            var departments = (await catalog.GetCategories()).Departments.ToList();
            cache.Set(Key, (IReadOnlyList<DepartmentModel>)departments, TimeSpan.FromMinutes(2));
            return departments;
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not load the category menu");
            return [];
        }
    }
}
