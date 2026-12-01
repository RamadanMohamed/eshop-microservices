using Shopping.Web.Models.Inventory;

namespace Shopping.Web.Services;

public interface IInventoryService
{
    [Get("/inventory-service/inventory/{productId}")]
    Task<GetInventoryItemResponse> GetStock(Guid productId);
}
