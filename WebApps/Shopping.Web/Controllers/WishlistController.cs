namespace Shopping.Web.Controllers;

[Authorize]
public class WishlistController(ICustomerService customers, ILogger<WishlistController> logger) : Controller
{
    public async Task<IActionResult> Index() => View(await customers.GetWishlist());

    [HttpPost]
    public async Task<IActionResult> Add(Guid productId, string? returnUrl)
    {
        try
        {
            await customers.AddToWishlist(productId);
            TempData["WishlistMessage"] = "Saved to your wishlist.";
        }
        catch (ApiException ex)
        {
            logger.LogWarning(ex, "Add to wishlist failed");
            TempData["WishlistMessage"] = ApiErrors.Message(ex);
        }
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Remove(Guid productId)
    {
        await customers.RemoveFromWishlist(productId);
        return RedirectToAction(nameof(Index));
    }
}
