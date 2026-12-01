using BuildingBlocks.Exceptions;

namespace Inventory.Api.Exceptions;

public class InventoryItemNotFoundException(Guid productId)
	: NotFoundException("InventoryItem", productId);
