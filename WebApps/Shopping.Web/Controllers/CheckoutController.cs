using Shopping.Web.Models.Customer;
using Shopping.Web.Models.Loyalty;
using Shopping.Web.Models.Shipping;

namespace Shopping.Web.Controllers;

[Authorize]
public class CheckoutController : Controller
{
    private readonly IBasketService _basketService;
    private readonly ILoyaltyService _loyaltyService;
    private readonly ICustomerService _customerService;
    private readonly ICurrentShopper _shopper;
    private readonly ILogger<CheckoutController> _logger;

    public CheckoutController(IBasketService basketService, ILoyaltyService loyaltyService, ICustomerService customerService,
                              ICurrentShopper shopper, ILogger<CheckoutController> logger)
    {
        _basketService = basketService;
        _loyaltyService = loyaltyService;
        _customerService = customerService;
        _shopper = shopper;
        _logger = logger;
    }

    /// <param name="addressId">Saved address to ship to (defaults to the default address).</param>
    /// <param name="shippingMethod">Chosen delivery option (defaults to the cheapest).</param>
    public async Task<IActionResult> Index(Guid? addressId, string? shippingMethod)
    {
        var cart = await _basketService.LoadUserBasket(_shopper.UserName);
        if (cart.Items.Count == 0)
            return RedirectToAction("Index", "Cart");

        await LoadPageData(cart, addressId, shippingMethod);
        return View(cart);
    }

    [HttpPost]
    public async Task<IActionResult> Checkout(BasketCheckoutModel order)
    {
        var cart = await _basketService.LoadUserBasket(_shopper.UserName);

        // Who is ordering comes from the sign-in, not the form: fill it in before validation
        // (non-nullable model properties are implicitly required)
        order.UserName = _shopper.UserName;
        order.CustomerId = _shopper.CustomerId;
        ModelState.Remove(nameof(order.UserName));
        ModelState.Remove(nameof(order.CustomerId));
        ModelState.Remove(nameof(order.TotalPrice));
        ViewBag.Posted = order; // keep what the customer typed if we show the form again

        // Catch point mistakes here; otherwise the order would be created and then cancelled
        if (order.LoyaltyPointsToRedeem > 0)
        {
            var loyalty = await LoadLoyalty();
            if (order.LoyaltyPointsToRedeem < 100)
                ModelState.AddModelError(nameof(order.LoyaltyPointsToRedeem), "Redeem at least 100 points, or 0.");
            else if (loyalty is null || order.LoyaltyPointsToRedeem > loyalty.PointsBalance)
                ModelState.AddModelError(nameof(order.LoyaltyPointsToRedeem), "You don't have that many points.");
        }

        if (!ModelState.IsValid)
        {
            await LoadPageData(cart, null, order.ShippingMethod);
            return View("Index", cart);
        }

        order.TotalPrice = cart.TotalPrice;
        order.LoyaltyPointsToRedeem = Math.Max(0, order.LoyaltyPointsToRedeem);

        try
        {
            var result = await _basketService.CheckoutBasket(new CheckoutBasketRequest(order));
            if (!result.IsSuccess)
            {
                TempData["CartError"] = "Your basket is empty.";
                return RedirectToAction("Index", "Cart");
            }
        }
        catch (ApiException ex)
        {
            ModelState.AddModelError(string.Empty, ApiErrors.Message(ex));
            await LoadPageData(cart, null, order.ShippingMethod);
            return View("Index", cart);
        }

        return RedirectToAction("OrderSubmitted", "Confirmation");
    }

    private async Task LoadPageData(ShoppingCartModel cart, Guid? addressId, string? shippingMethod)
    {
        ViewBag.Loyalty = await LoadLoyalty();

        CustomerProfileModel? profile = null;
        try
        {
            profile = await _customerService.GetMyProfile();
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            _logger.LogWarning(ex, "Could not load customer profile");
        }
        ViewBag.Profile = profile;

        var address = profile?.Addresses.FirstOrDefault(a => a.Id == addressId)
                      ?? profile?.Addresses.FirstOrDefault(a => a.IsDefault)
                      ?? profile?.Addresses.FirstOrDefault();
        ViewBag.Address = address;
        ViewBag.Email = _shopper.Email;

        // Shipping options and tax need an address; without one the page asks for it first
        if (address is not null)
        {
            try
            {
                ViewBag.Totals = await _basketService.GetCheckoutSummary(_shopper.UserName, address.Country, address.State, shippingMethod);
            }
            catch (ApiException ex)
            {
                ViewBag.TotalsError = ApiErrors.Message(ex);
            }
        }
    }

    // The checkout page still works if the Loyalty service is down; it just hides points
    private async Task<LoyaltyAccountModel?> LoadLoyalty()
    {
        try
        {
            return (await _loyaltyService.GetAccount(_shopper.CustomerId)).Account;
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            _logger.LogWarning(ex, "Could not load loyalty balance");
            return null;
        }
    }
}
