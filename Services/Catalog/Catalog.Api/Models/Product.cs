namespace Catalog.Api.Models
{
	public class Product
	{
        public Guid Id { get; set; }
        public string Name { get; set; } = default!;
        public List<string> Category { get; set; } = new();

        /// <summary>Top-level group the categories belong to (see CategoryTaxonomy); set whenever categories change.</summary>
        public string Department { get; set; } = CategoryTaxonomy.OtherDepartment;
        public string Description { get; set; } = string.Empty;
        public string? Brand { get; set; }

        /// <summary>Main image (file name under the shop's /images/product folder).</summary>
        public string ImageFile { get; set; } = default!;

        /// <summary>Extra gallery images.</summary>
        public List<string> Images { get; set; } = new();

        /// <summary>Selectable options (colour/size) with an optional price difference.</summary>
        public List<ProductVariant> Variants { get; set; } = new();

        /// <summary>List price.</summary>
        public decimal Price { get; set; }

        // Scheduled sale. CurrentPrice is stored (kept fresh by SalePriceRefresher) so it can be filtered and sorted on.
        public decimal? SalePrice { get; set; }
        public DateTime? SaleStartsAt { get; set; }
        public DateTime? SaleEndsAt { get; set; }

        /// <summary>Price a customer pays right now (sale price while a sale is running, else the list price).</summary>
        public decimal CurrentPrice { get; set; }
        public bool IsOnSale { get; set; }

        public bool IsActive { get; set; } = true;

        /// <summary>Where an imported product came from, e.g. "dummyjson:12" (null for products created here).</summary>
        public string? ExternalRef { get; set; }

        // Maintained from the Review service
        public double AverageRating { get; set; }
        public int ReviewCount { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public bool SaleRunningAt(DateTime nowUtc) =>
            SalePrice is not null && SalePrice < Price &&
            (SaleStartsAt is null || nowUtc >= SaleStartsAt) &&
            (SaleEndsAt is null || nowUtc <= SaleEndsAt);

        /// <summary>Recalculate CurrentPrice/IsOnSale. Returns true when the price a customer pays changed.</summary>
        public bool RefreshPrice(DateTime nowUtc)
        {
            var onSale = SaleRunningAt(nowUtc);
            var current = onSale ? SalePrice!.Value : Price;
            var changed = current != CurrentPrice || onSale != IsOnSale;
            CurrentPrice = current;
            IsOnSale = onSale;
            return changed;
        }
    }

    public class ProductVariant
    {
        public string Sku { get; set; } = default!;
        public string? Color { get; set; }
        public string? Size { get; set; }
        public decimal PriceAdjustment { get; set; }
    }
}
