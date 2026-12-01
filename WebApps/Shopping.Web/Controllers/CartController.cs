namespace Shopping.Web.Controllers;

[Authorize]
public class CartController : Controller
{
    private readonly IBasketService _basketService;
    private readonly ICurrentShopper _shopper;
    private readonly ILogger<CartController> _logger;

    public CartController(IBasketService basketService, ICurrentShopper shopper, ILogger<CartController> logger)
    {
        _basketService = basketService;
        _shopper = shopper;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        var cart = await _basketService.LoadUserBasket(_shopper.UserName);
        return View(cart);
    }

    [HttpPost]
    public async Task<IActionResult> UpdateQuantity(Guid productId, string? color, int quantity)
    {
        var cart = await _basketService.LoadUserBasket(_shopper.UserName);
        var line = cart.Items.FirstOrDefault(x => x.ProductId == productId && x.Color == color);
        if (line is not null)
        {
            if (quantity <= 0) cart.Items.Remove(line);
            else line.Quantity = Math.Min(quantity, 100);
            await Store(cart);
        }
        return RedirectToAction("Index");
    }

    [HttpPost]
    public async Task<IActionResult> RemoveFromCart(Guid productId)
    {
        var cart = await _basketService.LoadUserBasket(_shopper.UserName);
        cart.Items.RemoveAll(x => x.ProductId == productId);
        await Store(cart);
        return RedirectToAction("Index");
    }

    [HttpPost]
    public async Task<IActionResult> ApplyCoupon(string code, string? returnTo)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            TempData["CouponError"] = "Enter a coupon code.";
        }
        else
        {
            try
            {
                var result = await _basketService.ApplyCoupon(_shopper.UserName, new ApplyCouponRequest(code.Trim()));
                TempData["CouponMessage"] = $"Coupon {result.Cart.CouponCode} applied: {result.Message}";
            }
            catch (ApiException ex)
            {
                TempData["CouponError"] = ApiErrors.Message(ex);
            }
        }

        return returnTo == "Checkout" ? RedirectToAction("Index", "Checkout") : RedirectToAction("Index");
    }

    [HttpPost]
    public async Task<IActionResult> RemoveCoupon(string? returnTo)
    {
        try
        {
            await _basketService.RemoveCoupon(_shopper.UserName);
        }
        catch (ApiException ex)
        {
            TempData["CouponError"] = ApiErrors.Message(ex);
        }

        return returnTo == "Checkout" ? RedirectToAction("Index", "Checkout") : RedirectToAction("Index");
    }

    private async Task Store(ShoppingCartModel cart)
    {
        try
        {
            await _basketService.StoreBasket(new StoreBasketRequest(cart));
        }
        catch (ApiException ex)
        {
            _logger.LogWarning(ex, "Storing basket failed");
            TempData["CartError"] = ApiErrors.Message(ex);
        }
    }
}
