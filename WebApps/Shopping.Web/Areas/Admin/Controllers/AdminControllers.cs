using Shopping.Web.Models.Admin;
using Shopping.Web.Models.Review;
using Shopping.Web.Models.Shipping;

namespace Shopping.Web.Areas.Admin.Controllers;

/// <summary>Base for back-office pages: staff only, and API errors become a message instead of a crash.</summary>
[Area("Admin"), Authorize(Policy = "admin")]
public abstract class AdminControllerBase : Controller
{
    protected async Task<IActionResult> Run(Func<Task> action, string success, string redirectAction, object? routeValues = null)
    {
        try
        {
            await action();
            TempData["AdminMessage"] = success;
        }
        catch (ApiException ex)
        {
            TempData["AdminError"] = ApiErrors.Message(ex);
        }
        return RedirectToAction(redirectAction, routeValues);
    }
}

public class DashboardController(IAdminService admin, ILogger<DashboardController> logger) : AdminControllerBase
{
    public async Task<IActionResult> Index(DateTime? from, DateTime? to)
    {
        // Each panel loads on its own: one service being down shows a note on that panel instead of breaking the page
        var failed = new List<string>();
        async Task<T?> Load<T>(string panel, Func<Task<T>> call) where T : class
        {
            try { return await call(); }
            catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
            {
                logger.LogWarning(ex, "Dashboard panel {Panel} failed to load", panel);
                lock (failed) failed.Add(panel);
                return null;
            }
        }

        var sales = Load("Sales", () => admin.GetSales(from, to));
        var top = Load("Top products", () => admin.GetTopProducts(from, to, 10));
        var coupons = Load("Coupon usage", () => admin.GetCouponUsage(from, to));
        var lowStock = Load("Low stock", () => admin.GetLowStock());
        var toShip = Load("Orders to ship", () => admin.SearchOrders(OrderStatus.Paid, null, 0, 1));
        var returns = Load("Returns", () => admin.GetReturns(ReturnStatus.Requested, 0, 1));
        await Task.WhenAll(sales, top, coupons, lowStock, toShip, returns);

        if (failed.Count > 0)
            TempData["AdminError"] = $"Some figures couldn't be loaded right now: {string.Join(", ", failed)}.";

        var today = DateTime.UtcNow.Date;
        return View(new DashboardModel
        {
            Sales = sales.Result ?? SalesSummaryModel.Empty(from ?? today.AddDays(-30), to ?? today),
            TopProducts = top.Result ?? [],
            Coupons = coupons.Result ?? [],
            LowStock = lowStock.Result?.Items ?? [],
            OrdersToShip = (int)(toShip.Result?.Orders.Count ?? 0),
            PendingReturns = (int)(returns.Result?.Returns.Count ?? 0)
        });
    }
}

public class OrdersController(IAdminService admin) : AdminControllerBase
{
    public async Task<IActionResult> Index(OrderStatus? status, string? search, int page = 0)
    {
        ViewBag.Status = status;
        ViewBag.Search = search;
        ViewBag.Page = page;
        return View((await admin.SearchOrders(status, search, page, 20)).Orders);
    }

    [HttpPost]
    public Task<IActionResult> Ship(Guid orderId, string carrier, string trackingNumber) =>
        Run(() => admin.ShipOrder(orderId, new ShipOrderRequest(carrier, trackingNumber)), "Order marked as shipped.", nameof(Index));

    [HttpPost]
    public Task<IActionResult> Deliver(Guid orderId) =>
        Run(() => admin.DeliverOrder(orderId), "Order marked as delivered.", nameof(Index));

    [HttpPost]
    public Task<IActionResult> Cancel(Guid orderId, string reason) =>
        Run(() => admin.CancelOrder(orderId, new CancelOrderRequest(string.IsNullOrWhiteSpace(reason) ? "Cancelled by staff" : reason)),
            "Cancellation requested; stock, payment and points are being returned.", nameof(Index));
}

public class ReturnsController(IAdminService admin) : AdminControllerBase
{
    public async Task<IActionResult> Index(ReturnStatus? status = ReturnStatus.Requested)
    {
        ViewBag.Status = status;
        return View((await admin.GetReturns(status, 0, 50)).Returns);
    }

    [HttpPost]
    public Task<IActionResult> Approve(Guid returnId) =>
        Run(() => admin.ApproveReturn(returnId), "Return approved.", nameof(Index));

    [HttpPost]
    public Task<IActionResult> Reject(Guid returnId, string reason) =>
        Run(() => admin.RejectReturn(returnId, new RejectReturnRequest(reason)), "Return rejected.", nameof(Index));

    [HttpPost]
    public Task<IActionResult> Complete(Guid returnId) =>
        Run(() => admin.CompleteReturn(returnId), "Items received: customer refunded and stock updated.", nameof(Index),
            new { status = ReturnStatus.Approved });
}

public class InventoryController(IAdminService admin) : AdminControllerBase
{
    public async Task<IActionResult> Index() => View((await admin.GetInventory(0, 200)).Items);

    [HttpPost]
    public Task<IActionResult> Adjust(Guid productId, int quantityChange, string reason) =>
        Run(() => admin.AdjustStock(productId, new AdjustStockRequest(quantityChange, reason)), "Stock updated.", nameof(Index));
}

public class CouponsController(IAdminService admin) : AdminControllerBase
{
    public async Task<IActionResult> Index() => View(await admin.GetCoupons());

    [HttpPost]
    public Task<IActionResult> Create(CouponCodeModel coupon) =>
        Run(() => admin.CreateCoupon(coupon), $"Coupon {coupon.Code} created.", nameof(Index));

    [HttpPost]
    public Task<IActionResult> Deactivate(string code) =>
        Run(() => admin.DeactivateCoupon(code), $"Coupon {code} deactivated.", nameof(Index));
}

public class ProductsController(IAdminService admin, ICatalogService catalog) : AdminControllerBase
{
    public async Task<IActionResult> Index(string? search, int page = 1)
    {
        var result = await admin.GetAllProducts(Math.Max(1, page), 50, search);
        ViewBag.Search = search;
        ViewBag.Page = result.PageNumber;
        ViewBag.PageCount = result.PageCount;
        ViewBag.TotalCount = result.TotalCount;
        return View(result.Products);
    }

    public async Task<IActionResult> Edit(Guid? id)
    {
        if (id is null)
            return View(new ProductFormModel());

        var product = (await catalog.GetProduct(id.Value)).Product;
        ViewBag.Product = product;
        return View(new ProductFormModel
        {
            Id = product.Id,
            Name = product.Name,
            Categories = string.Join(", ", product.Category),
            Description = product.Description,
            Brand = product.Brand,
            ImageFile = product.ImageFile,
            Price = product.Price,
            IsActive = product.IsActive
        });
    }

    [HttpPost]
    public Task<IActionResult> Save(ProductFormModel form)
    {
        var request = new ProductRequest(form.Id, form.Name,
            form.Categories.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
            form.Description, form.ImageFile, form.Price, form.Brand, form.IsActive);
        return form.Id is null
            ? Run(() => admin.CreateProduct(request), "Product created (a stock record was opened in Inventory).", nameof(Index))
            : Run(() => admin.UpdateProduct(request), "Product saved.", nameof(Index));
    }

    [HttpPost]
    public Task<IActionResult> Delete(Guid id) =>
        Run(() => admin.DeleteProduct(id), "Product deleted.", nameof(Index));

    /// <summary>Import or refresh products from the free DummyJSON catalog (new ones arrive with stock).</summary>
    [HttpPost]
    public async Task<IActionResult> Import()
    {
        try
        {
            var r = await admin.ImportProducts();
            TempData["AdminMessage"] = $"Product import done: {r.Created} added, {r.Updated} updated, {r.Unchanged} unchanged.";
        }
        catch (ApiException ex)
        {
            TempData["AdminError"] = ApiErrors.Message(ex);
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public Task<IActionResult> Sale(Guid id, decimal salePrice, DateTime? startsAt, DateTime? endsAt) =>
        Run(() => admin.SetSale(id, new SalePriceRequest(salePrice, startsAt?.ToUniversalTime(), endsAt?.ToUniversalTime())),
            "Sale scheduled.", nameof(Edit), new { id });

    [HttpPost]
    public Task<IActionResult> EndSale(Guid id) =>
        Run(() => admin.EndSale(id), "Sale ended.", nameof(Edit), new { id });
}

public class CustomersController(IAdminService admin) : AdminControllerBase
{
    public async Task<IActionResult> Index(string? search, int page = 1)
    {
        ViewBag.Search = search;
        return View(await admin.GetCustomers(search, page, 50));
    }
}

public class ReviewsController(IAdminService admin) : AdminControllerBase
{
    public async Task<IActionResult> Index(ReviewStatus? status) => View(await admin.GetReviews(status, 200));

    [HttpPost]
    public Task<IActionResult> Hide(string reviewId, string? note) =>
        Run(() => admin.HideReview(reviewId, new ModerationRequest(note)), "Review hidden.", nameof(Index));

    [HttpPost]
    public Task<IActionResult> Show(string reviewId) =>
        Run(() => admin.ShowReview(reviewId), "Review published again.", nameof(Index));
}

public class ShipmentsController(IAdminService admin) : AdminControllerBase
{
    public async Task<IActionResult> Index(ShipmentStatus? status) => View(await admin.GetShipments(status, 200));

    [HttpPost]
    public Task<IActionResult> Track(Guid orderId, ShipmentStatus status, string description, string? location) =>
        Run(() => admin.AddTracking(orderId, new TrackingUpdateRequest(status, description, location)),
            status == ShipmentStatus.Delivered ? "Delivered: the order will be completed." : "Tracking updated.", nameof(Index));
}
