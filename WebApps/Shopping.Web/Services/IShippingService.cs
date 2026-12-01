using Shopping.Web.Models.Shipping;

namespace Shopping.Web.Services;

public interface IShippingService
{
    [Get("/shipping-service/shipments/{orderId}")]
    Task<ShipmentModel> GetShipment(Guid orderId);
}
