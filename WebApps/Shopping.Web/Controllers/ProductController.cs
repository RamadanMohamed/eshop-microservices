using Shopping.Web.Models.Review;

namespace Shopping.Web.Controllers;

public class ProductController : Controller
{
    private readonly ICatalogService _catalogService;
    private readonly IBasketService _basketService;
    private readonly IInventoryService _inventoryService;
    private readonly IReviewService _reviewService;
    private readonly ICurrentShopper _shopper;
    private readonly ILogger<ProductController> _logger;

    public ProductController(ICatalogService catalogService, IBasketService basketService, IInventoryService inventoryService,
                             IReviewService reviewService, ICurrentShopper shopper, ILogger<ProductController> logger)
    {
        _catalogService = catalogService;
        _basketService = basketService;
        _inventoryService = inventoryService;
        _reviewService = reviewService;
        _shopper = shopper;
        _logger = logger;
    }

    // Kept for old links: /Product?categoryName=...
    public async Task<IActionResult> Index([FromQuery] ProductSearchModel search, string? categoryName)
    {
        search.Category ??= categoryName;
        search.PageSize = Math.Clamp(search.PageSize, 1, 48);

        var products = _catalogService.SearchProducts(search);
        // Brands are limited to the chosen department/category so every brand option has results
        var categories = _catalogService.GetCategories(search.Department, search.Category);
        await Task.WhenAll(products, categories);

        return View(new ProductListPageModel
        {
            Search = search,
            Products = products.Result.Products,
            TotalCount = products.Result.TotalCount,
            PageCount = products.Result.PageCount,
            Departments = categories.Result.Departments,
            Brands = categories.Result.Brands
        });
    }

    public async Task<IActionResult> Detail(Guid productId, int reviewPage = 1)
    {
        var response = await _catalogService.GetProduct(productId);

        // null = stock unknown (not stocked, or the Inventory service is unreachable)
        try
        {
            ViewBag.Available = (await _inventoryService.GetStock(productId)).Item.Available;
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            ViewBag.Available = null;
        }

        try
        {
            ViewBag.Reviews = await _reviewService.GetProductReviews(productId, reviewPage, 5);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            _logger.LogWarning(ex, "Reviews unavailable for {ProductId}", productId);
            ViewBag.Reviews = null;
        }

        if (_shopper.IsSignedIn)
        {
            try
            {
                ViewBag.CanReview = await _reviewService.CanReview(productId);
            }
            catch (Exception ex) when (ex is ApiException or HttpRequestException)
            {
                ViewBag.CanReview = null;
            }
        }

        return View(response.Product);
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> AddToCart(Guid productId, string color = "Black", int quantity = 1, string? returnUrl = null)
    {
        var productResponse = await _catalogService.GetProduct(productId);
        var basket = await _basketService.LoadUserBasket(_shopper.UserName);

        basket.Items.Add(new ShoppingCartItemModel
        {
            ProductId = productId,
            ProductName = productResponse.Product.Name,
            Price = productResponse.Product.CurrentPrice, // the basket service re-prices from Catalog anyway
            Quantity = Math.Clamp(quantity, 1, 100),
            Color = color
        });

        try
        {
            await _basketService.StoreBasket(new StoreBasketRequest(basket));
        }
        catch (ApiException ex)
        {
            TempData["CartError"] = ApiErrors.Message(ex);
        }

        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction("Index", "Cart");
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Review(Guid productId, int rating, string title, string? body)
    {
        try
        {
            await _reviewService.SaveReview(new SaveReviewRequest(productId, rating, title, body));
            TempData["ReviewMessage"] = "Thanks! Your review is published.";
        }
        catch (ApiException ex)
        {
            TempData["ReviewError"] = ApiErrors.Message(ex);
        }
        return RedirectToAction(nameof(Detail), new { productId });
    }
}
