using Shopping.Web.Models.Loyalty;

namespace Shopping.Web.Controllers;

[Authorize]
public class LoyaltyController : Controller
{
    private readonly ILoyaltyService _loyaltyService;
    private readonly ICurrentShopper _shopper;

    public LoyaltyController(ILoyaltyService loyaltyService, ICurrentShopper shopper)
    {
        _loyaltyService = loyaltyService;
        _shopper = shopper;
    }

    public async Task<IActionResult> Index()
    {
        var account = await _loyaltyService.GetAccount(_shopper.CustomerId);
        var transactions = await _loyaltyService.GetTransactions(_shopper.CustomerId);
        return View(new LoyaltyPageModel
        {
            Account = account.Account,
            Transactions = transactions.Transactions
        });
    }
}
