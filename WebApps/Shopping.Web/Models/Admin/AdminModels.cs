using Shopping.Web.Models.Customer;
using Shopping.Web.Models.Inventory;
using Shopping.Web.Models.Review;
using Shopping.Web.Models.Shipping;

namespace Shopping.Web.Models.Admin;

// ── Reports ─────────────────────────────────────────────────────────────────
public record DailyRevenueModel(DateOnly Day, int Orders, decimal Revenue);
public record SalesSummaryModel(
    DateTime From, DateTime To,
    int OrdersPlaced, int OrdersPaid, int OrdersCancelled,
    Dictionary<string, int> OrdersByStatus,
    decimal GrossRevenue, decimal Refunds, decimal NetRevenue, decimal AverageOrderValue,
    decimal CouponDiscounts, decimal LoyaltyDiscounts, decimal ShippingCollected, decimal TaxCollected,
    int ReturnsRequested, int ReturnsCompleted,
    List<DailyRevenueModel> Daily)
{
    /// <summary>All-zero summary, shown when the sales report can't be loaded.</summary>
    public static SalesSummaryModel Empty(DateTime from, DateTime to) =>
        new(from, to, 0, 0, 0, [], 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, []);
}
public record ProductSalesModel(Guid ProductId, string ProductName, int UnitsSold, decimal Revenue, int UnitsReturned, double ReturnRate);
public record CouponUsageModel(string CouponCode, int Orders, decimal TotalDiscount, decimal Revenue);

public class DashboardModel
{
    public SalesSummaryModel Sales { get; set; } = default!;
    public List<ProductSalesModel> TopProducts { get; set; } = [];
    public List<CouponUsageModel> Coupons { get; set; } = [];
    public List<InventoryItemModel> LowStock { get; set; } = [];
    public int PendingReturns { get; set; }
    public int OrdersToShip { get; set; }
}

// ── Orders / returns ────────────────────────────────────────────────────────
public record GetPagedReturnsResponse(Ordering.PaginatedResult<Ordering.ReturnRequestModel> Returns);
public record ShipOrderRequest(string Carrier, string TrackingNumber);
public record RejectReturnRequest(string Reason);

// ── Inventory ───────────────────────────────────────────────────────────────
public record GetInventoryResponse(Ordering.PaginatedResult<InventoryItemModel> Items);
public record GetLowStockResponse(List<InventoryItemModel> Items);
public record AdjustStockRequest(int QuantityChange, string Reason);
public record CreateInventoryItemRequest(Guid ProductId, string ProductName, int OnHand, int ReorderLevel);

// ── Coupons ─────────────────────────────────────────────────────────────────
public enum CouponDiscountType { Percentage = 1, FixedAmount = 2 }

public class CouponCodeModel
{
    public int Id { get; set; }
    public string Code { get; set; } = default!;
    public string Description { get; set; } = string.Empty;
    public CouponDiscountType DiscountType { get; set; }
    public decimal Value { get; set; }
    public decimal MinimumOrderAmount { get; set; }
    public decimal? MaximumDiscountAmount { get; set; }
    public DateTime? StartsAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public int? MaxUses { get; set; }
    public int UsedCount { get; set; }
    public bool IsActive { get; set; } = true;
}

// ── Products ────────────────────────────────────────────────────────────────
public class ProductFormModel
{
    public Guid? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Categories { get; set; } = string.Empty;   // comma separated
    public string Description { get; set; } = string.Empty;
    public string? Brand { get; set; }
    public string ImageFile { get; set; } = "product-1.png";
    public decimal Price { get; set; }
    public bool IsActive { get; set; } = true;
}

public record ProductRequest(Guid? Id, string Name, List<string> Category, string Description, string ImageFile,
                             decimal Price, string? Brand, bool IsActive);
public record SalePriceRequest(decimal SalePrice, DateTime? StartsAt, DateTime? EndsAt);
public record CreateProductResponse(Guid Id);

/// <summary>Result of importing the external product feed.</summary>
public record ImportProductsResponse(int Created, int Updated, int Unchanged, int Total);

// ── Customers ───────────────────────────────────────────────────────────────
public record CustomersPageResponse(List<CustomerProfileModel> Customers, long TotalCount, int PageNumber, int PageSize);
