namespace Shopping.Web.Controllers;

[Authorize]
public class ReturnController : Controller
{
    private readonly IOrderingService _orderingService;
    private readonly ICatalogService _catalogService;
    private readonly ICurrentShopper _shopper;
    private readonly ILogger<ReturnController> _logger;

    public ReturnController(IOrderingService orderingService, ICatalogService catalogService, ICurrentShopper shopper,
                            ILogger<ReturnController> logger)
    {
        _orderingService = orderingService;
        _catalogService = catalogService;
        _shopper = shopper;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        var response = await _orderingService.GetReturnsByCustomer(_shopper.CustomerId);
        return View(response.Returns);
    }

    public async Task<IActionResult> Create(Guid orderId)
    {
        var order = (await _orderingService.GetOrder(orderId)).Order;
        if (!order.CanReturn)
        {
            TempData["OrderError"] = $"This order can't be returned (it is {order.Status}).";
            return RedirectToAction("Index", "Order");
        }

        var form = new ReturnFormModel { OrderId = orderId };
        foreach (var item in order.OrderItems)
        {
            form.Lines.Add(new ReturnFormLine
            {
                ProductId = item.ProductId,
                ProductName = await ProductName(item.ProductId),
                OrderedQuantity = item.Quantity,
                Price = item.Price
            });
        }
        return View(form);
    }

    [HttpPost]
    public async Task<IActionResult> Create(ReturnFormModel form)
    {
        var lines = form.Lines
            .Where(l => l.Quantity > 0)
            .Select(l => new ReturnLineModel(l.ProductId, l.Quantity))
            .ToList();

        if (lines.Count == 0)
            ModelState.AddModelError(string.Empty, "Choose at least one item to return.");
        if (string.IsNullOrWhiteSpace(form.Reason))
            ModelState.AddModelError(nameof(form.Reason), "Tell us why you're returning the items.");

        if (ModelState.IsValid)
        {
            try
            {
                var result = await _orderingService.RequestReturn(form.OrderId, new RequestReturnRequest(lines, form.Reason));
                TempData["ReturnMessage"] = $"Return requested. Expected refund: ${result.RefundAmount:0.00}.";
                return RedirectToAction("Index");
            }
            catch (ApiException ex)
            {
                ModelState.AddModelError(string.Empty, ApiErrors.Message(ex));
            }
        }

        return View(form);
    }

    private async Task<string> ProductName(Guid productId)
    {
        try
        {
            return (await _catalogService.GetProduct(productId)).Product.Name;
        }
        catch (ApiException)
        {
            return productId.ToString();
        }
    }
}
