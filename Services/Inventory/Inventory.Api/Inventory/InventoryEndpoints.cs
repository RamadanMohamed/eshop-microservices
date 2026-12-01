namespace Inventory.Api.Inventory;

public record CreateInventoryItemRequest(Guid ProductId, string ProductName, int OnHand, int ReorderLevel);
public record UpdateInventoryItemRequest(string ProductName, int ReorderLevel);
public record AdjustStockRequest(int QuantityChange, string Reason);

public class InventoryEndpoints : ICarterModule
{
	public void AddRoutes(IEndpointRouteBuilder app)
	{
		// Staff only, except the single-product stock level the shop shows on product pages
		var group = app.MapGroup("/inventory").WithTags("Inventory")
			.RequireAuthorization(BuildingBlocks.Security.EShopPolicies.Admin);

		group.MapGet("/", async (int? pageIndex, int? pageSize, ISender sender) =>
				Results.Ok(await sender.Send(new GetInventoryQuery(pageIndex ?? 0, pageSize ?? 20))))
			.WithName("GetInventory")
			.WithSummary("List stock levels for all products");

		group.MapGet("/low-stock", async (ISender sender) =>
				Results.Ok(await sender.Send(new GetLowStockQuery())))
			.WithName("GetLowStock")
			.WithSummary("Products at or below their reorder level");

		group.MapGet("/{productId:guid}", async (Guid productId, ISender sender) =>
				Results.Ok(await sender.Send(new GetInventoryItemQuery(productId))))
			.AllowAnonymous()
			.WithName("GetInventoryItem")
			.WithSummary("Stock level for one product");

		group.MapGet("/{productId:guid}/movements", async (Guid productId, int? take, ISender sender) =>
				Results.Ok(await sender.Send(new GetStockMovementsQuery(productId, take ?? 50))))
			.WithName("GetStockMovements")
			.WithSummary("Stock history for one product");

		group.MapGet("/reservations/{orderId:guid}", async (Guid orderId, ISender sender) =>
				Results.Ok(await sender.Send(new GetReservationQuery(orderId))))
			.WithName("GetReservation")
			.WithSummary("Stock reserved for an order");

		group.MapPost("/", async (CreateInventoryItemRequest request, ISender sender) =>
			{
				var result = await sender.Send(new CreateInventoryItemCommand(
					request.ProductId, request.ProductName, request.OnHand, request.ReorderLevel));
				return Results.Created($"/inventory/{result.ProductId}", result);
			})
			.WithName("CreateInventoryItem")
			.WithSummary("Create a stock record for a product");

		group.MapPut("/{productId:guid}", async (Guid productId, UpdateInventoryItemRequest request, ISender sender) =>
				Results.Ok(await sender.Send(new UpdateInventoryItemCommand(productId, request.ProductName, request.ReorderLevel))))
			.WithName("UpdateInventoryItem")
			.WithSummary("Change product name or reorder level");

		group.MapPost("/{productId:guid}/adjust", async (Guid productId, AdjustStockRequest request, ISender sender) =>
				Results.Ok(await sender.Send(new AdjustStockCommand(productId, request.QuantityChange, request.Reason))))
			.WithName("AdjustStock")
			.WithSummary("Receive stock (positive) or write it off (negative)");

		group.MapDelete("/{productId:guid}", async (Guid productId, ISender sender) =>
				Results.Ok(await sender.Send(new DeleteInventoryItemCommand(productId))))
			.WithName("DeleteInventoryItem")
			.WithSummary("Remove a product's stock record");
	}
}
