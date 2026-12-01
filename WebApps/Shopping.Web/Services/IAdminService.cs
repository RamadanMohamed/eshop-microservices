using Shopping.Web.Models.Admin;
using Shopping.Web.Models.Review;
using Shopping.Web.Models.Shipping;

namespace Shopping.Web.Services;

/// <summary>Back-office calls (every endpoint requires the "admin" role at the service).</summary>
public interface IAdminService
{
    // Reports
    [Get("/ordering-service/reports/sales")]
    Task<SalesSummaryModel> GetSales(DateTime? from = null, DateTime? to = null);

    [Get("/ordering-service/reports/top-products")]
    Task<List<ProductSalesModel>> GetTopProducts(DateTime? from = null, DateTime? to = null, int? take = 10);

    [Get("/ordering-service/reports/coupons")]
    Task<List<CouponUsageModel>> GetCouponUsage(DateTime? from = null, DateTime? to = null);

    // Orders
    [Get("/ordering-service/admin/orders")]
    Task<GetOrdersResponse> SearchOrders(OrderStatus? status = null, string? search = null, int? pageIndex = 0, int? pageSize = 20);

    [Post("/ordering-service/orders/{orderId}/ship")]
    Task ShipOrder(Guid orderId, ShipOrderRequest request);

    [Post("/ordering-service/orders/{orderId}/deliver")]
    Task DeliverOrder(Guid orderId);

    [Post("/ordering-service/orders/{orderId}/cancel")]
    Task CancelOrder(Guid orderId, CancelOrderRequest request);

    // Returns
    [Get("/ordering-service/returns")]
    Task<GetPagedReturnsResponse> GetReturns(ReturnStatus? status = null, int? pageIndex = 0, int? pageSize = 20);

    [Post("/ordering-service/returns/{returnId}/approve")]
    Task ApproveReturn(Guid returnId);

    [Post("/ordering-service/returns/{returnId}/reject")]
    Task RejectReturn(Guid returnId, RejectReturnRequest request);

    [Post("/ordering-service/returns/{returnId}/complete")]
    Task CompleteReturn(Guid returnId);

    // Inventory
    [Get("/inventory-service/inventory")]
    Task<GetInventoryResponse> GetInventory(int? pageIndex = 0, int? pageSize = 50);

    [Get("/inventory-service/inventory/low-stock")]
    Task<GetLowStockResponse> GetLowStock();

    [Post("/inventory-service/inventory/{productId}/adjust")]
    Task AdjustStock(Guid productId, AdjustStockRequest request);

    [Post("/inventory-service/inventory")]
    Task CreateInventoryItem(CreateInventoryItemRequest request);

    // Coupons
    [Get("/discount-service/coupon-codes")]
    Task<List<CouponCodeModel>> GetCoupons();

    [Post("/discount-service/coupon-codes")]
    Task CreateCoupon(CouponCodeModel coupon);

    [Post("/discount-service/coupon-codes/{code}/deactivate")]
    Task DeactivateCoupon(string code);

    // Products
    [Get("/catalog-service/products?includeInactive=true")]
    Task<GetProductsResponse> GetAllProducts(int? pageNumber = 1, int? pageSize = 50, string? search = null);

    [Post("/catalog-service/products")]
    Task<CreateProductResponse> CreateProduct(ProductRequest request);

    [Put("/catalog-service/products")]
    Task UpdateProduct(ProductRequest request);

    [Delete("/catalog-service/products/{productId}")]
    Task DeleteProduct(Guid productId);

    [Post("/catalog-service/products/import")]
    Task<ImportProductsResponse> ImportProducts();

    [Put("/catalog-service/products/{productId}/sale")]
    Task SetSale(Guid productId, SalePriceRequest request);

    [Delete("/catalog-service/products/{productId}/sale")]
    Task EndSale(Guid productId);

    // Customers
    [Get("/customer-service/customers")]
    Task<CustomersPageResponse> GetCustomers(string? search = null, int? pageNumber = 1, int? pageSize = 20);

    // Reviews
    [Get("/review-service/reviews")]
    Task<List<ReviewModel>> GetReviews(ReviewStatus? status = null, int? take = 100);

    [Post("/review-service/reviews/{reviewId}/hide")]
    Task HideReview(string reviewId, ModerationRequest request);

    [Post("/review-service/reviews/{reviewId}/show")]
    Task ShowReview(string reviewId);

    // Shipments
    [Get("/shipping-service/shipments")]
    Task<List<ShipmentModel>> GetShipments(ShipmentStatus? status = null, int? take = 100);

    [Post("/shipping-service/shipments/{orderId}/tracking")]
    Task AddTracking(Guid orderId, TrackingUpdateRequest update);
}
