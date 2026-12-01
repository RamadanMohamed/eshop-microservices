namespace Shopping.Web.Models.Catalog;

public class ProductModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = default!;
    public List<string> Category { get; set; } = new();
    public string? Department { get; set; }
    public string Description { get; set; } = default!;
    public string? Brand { get; set; }
    public string ImageFile { get; set; } = default!;
    public List<string> Images { get; set; } = new();
    public List<ProductVariantModel> Variants { get; set; } = new();
    public decimal Price { get; set; }
    public decimal? SalePrice { get; set; }
    public DateTime? SaleStartsAt { get; set; }
    public DateTime? SaleEndsAt { get; set; }
    public decimal CurrentPrice { get; set; }
    public bool IsOnSale { get; set; }
    public bool IsActive { get; set; } = true;
    public double AverageRating { get; set; }
    public int ReviewCount { get; set; }
}

public class ProductVariantModel
{
    public string Sku { get; set; } = default!;
    public string? Color { get; set; }
    public string? Size { get; set; }
    public decimal PriceAdjustment { get; set; }
}

public enum ProductSort
{
    Relevance,
    Name,
    PriceAsc,
    PriceDesc,
    Rating,
    Newest
}

/// <summary>Search/filter state of the product list page (also its query string).</summary>
public class ProductSearchModel
{
    public string? Search { get; set; }
    public string? Department { get; set; }
    public string? Category { get; set; }
    public string? Brand { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public bool? OnSale { get; set; }
    public double? MinRating { get; set; }
    public ProductSort Sort { get; set; } = ProductSort.Relevance;
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 12;
}

public class ProductListPageModel
{
    public ProductSearchModel Search { get; set; } = new();
    public IEnumerable<ProductModel> Products { get; set; } = [];
    public long TotalCount { get; set; }
    public long PageCount { get; set; }
    public IEnumerable<DepartmentModel> Departments { get; set; } = [];
    public IEnumerable<string> Brands { get; set; } = [];

    /// <summary>Department of the selected category (or the selected department).</summary>
    public string? ActiveDepartment =>
        Search.Department ?? Departments.FirstOrDefault(d => d.Categories.Any(c => c.Name == Search.Category))?.Name;
}

public record CategoryCountModel(string Name, int ProductCount);

public record DepartmentModel(string Name, string Icon, int ProductCount, string? ImageFile, IEnumerable<CategoryCountModel> Categories)
{
    /// <summary>Icon tag-helper name for this department.</summary>
    public string IconName => Icon switch
    {
        "electronics" => "device",
        "women" => "cart",
        "men" => "user",
        "beauty" => "sparkles",
        "home" => "home",
        "groceries" => "basket",
        "sports" => "trophy",
        "automotive" => "truck",
        _ => "tag"
    };
}

//wrapper classes
public record GetProductsResponse(IEnumerable<ProductModel> Products, long TotalCount = 0, int PageNumber = 1, int PageSize = 12, long PageCount = 1);
public record GetProductByCategoryResponse(IEnumerable<ProductModel> Products);
public record GetProductByIdResponse(ProductModel Product);
public record GetCategoriesResponse(IEnumerable<DepartmentModel> Departments, IEnumerable<CategoryCountModel> Categories, IEnumerable<string> Brands);
