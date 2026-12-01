namespace Shopping.Web.Models.Inventory;

public record InventoryItemModel(Guid ProductId, string ProductName, int OnHand, int Reserved,
                                 int Available, int ReorderLevel, bool IsLowStock, DateTime UpdatedAt);

public record GetInventoryItemResponse(InventoryItemModel Item);
