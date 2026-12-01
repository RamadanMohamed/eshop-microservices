namespace Shopping.Web.Controllers;

[Authorize]
public class OrderController : Controller
{
    private readonly IOrderingService _orderingService;
    private readonly IShippingService _shippingService;
    private readonly ICatalogService _catalogService;
    private readonly ICurrentShopper _shopper;
    private readonly ILogger<OrderController> _logger;

    public OrderController(IOrderingService orderingService, IShippingService shippingService, ICatalogService catalogService,
                           ICurrentShopper shopper, ILogger<OrderController> logger)
    {
        _orderingService = orderingService;
        _shippingService = shippingService;
        _catalogService = catalogService;
        _shopper = shopper;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        var response = await _orderingService.GetOrdersByCustomer(_shopper.CustomerId);
        var orders = response.Orders.OrderByDescending(o => o.CreatedAt).ToList();
        return View(orders);
    }

    public async Task<IActionResult> Detail(Guid id)
    {
        var order = (await _orderingService.GetOrder(id)).Order;

        try
        {
            ViewBag.Shipment = await _shippingService.GetShipment(id);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            ViewBag.Shipment = null; // not shipped yet
        }

        var names = new Dictionary<Guid, string>();
        foreach (var productId in order.OrderItems.Select(i => i.ProductId).Distinct())
        {
            try { names[productId] = (await _catalogService.GetProduct(productId)).Product.Name; }
            catch (ApiException) { names[productId] = "Product"; }
        }
        ViewBag.ProductNames = names;

        return View(order);
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(Guid orderId, string? reason)
    {
        try
        {
            await _orderingService.CancelOrder(orderId, new CancelOrderRequest(
                string.IsNullOrWhiteSpace(reason) ? "Cancelled by customer" : reason));
            TempData["OrderMessage"] = "Cancellation requested. Your payment and any points used will be refunded.";
        }
        catch (ApiException ex)
        {
            TempData["OrderError"] = ApiErrors.Message(ex);
        }
        return RedirectToAction("Index");
    }
}
