using System.Diagnostics;
using Shopping.Web.Models;

namespace Shopping.Web.Controllers;

public class HomeController : Controller
{
    private readonly ICatalogService _catalogService;
    private readonly ILogger<HomeController> _logger;

    public HomeController(ICatalogService catalogService, ILogger<HomeController> logger)
    {
        _catalogService = catalogService;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        var newest = await _catalogService.SearchProducts(new ProductSearchModel { Sort = ProductSort.Newest, PageSize = 8 });
        var onSale = await _catalogService.SearchProducts(new ProductSearchModel { OnSale = true, PageSize = 4 });
        var topRated = await _catalogService.SearchProducts(new ProductSearchModel { Sort = ProductSort.Rating, PageSize = 4 });
        ViewBag.OnSale = onSale.Products;
        ViewBag.TopRated = topRated.Products;
        return View(newest.Products);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
