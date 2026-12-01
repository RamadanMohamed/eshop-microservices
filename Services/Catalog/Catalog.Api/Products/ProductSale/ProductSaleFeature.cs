using BuildingBlocks.CQRS;
using BuildingBlocks.Marten.Outbox;
using BuildingBlocks.Messaging.Events;
using BuildingBlocks.Security;
using Catalog.Api.Exceptions;
using Catalog.Api.Models;
using FluentValidation;
using Marten;

namespace Catalog.Api.Products.ProductSale;

/// <summary>Schedule a sale price (optionally between two dates), or end it.</summary>
public record SetSalePriceCommand(Guid ProductId, decimal? SalePrice, DateTime? StartsAt, DateTime? EndsAt)
	: ICommand<SetSalePriceResult>;
public record SetSalePriceResult(decimal CurrentPrice, bool IsOnSale);

public class SetSalePriceValidator : AbstractValidator<SetSalePriceCommand>
{
	public SetSalePriceValidator()
	{
		RuleFor(x => x.ProductId).NotEmpty();
		RuleFor(x => x.SalePrice).GreaterThan(0).When(x => x.SalePrice is not null);
		RuleFor(x => x.EndsAt).GreaterThan(x => x.StartsAt)
			.When(x => x.StartsAt is not null && x.EndsAt is not null)
			.WithMessage("The sale must end after it starts");
	}
}

public class SetSalePriceHandler(IDocumentSession session) : ICommandHandler<SetSalePriceCommand, SetSalePriceResult>
{
	public async Task<SetSalePriceResult> Handle(SetSalePriceCommand command, CancellationToken cancellationToken)
	{
		var product = await session.LoadAsync<Product>(command.ProductId, cancellationToken)
			?? throw new ProductNotFoundException(command.ProductId);

		if (command.SalePrice is not null && command.SalePrice >= product.Price)
			throw new BuildingBlocks.Exceptions.BadRequestException("The sale price must be lower than the list price.");

		product.SalePrice = command.SalePrice;
		product.SaleStartsAt = command.SalePrice is null ? null : command.StartsAt;
		product.SaleEndsAt = command.SalePrice is null ? null : command.EndsAt;
		product.UpdatedAt = DateTime.UtcNow;

		if (product.RefreshPrice(DateTime.UtcNow))
			session.PublishToOutbox(new ProductUpdatedEvent
			{
				ProductId = product.Id,
				Name = product.Name,
				CurrentPrice = product.CurrentPrice
			});

		session.Update(product);
		await session.SaveChangesAsync(cancellationToken);
		return new SetSalePriceResult(product.CurrentPrice, product.IsOnSale);
	}
}

public record SetSalePriceRequest(decimal SalePrice, DateTime? StartsAt, DateTime? EndsAt);

public class ProductSaleEndpoints : ICarterModule
{
	public void AddRoutes(IEndpointRouteBuilder app)
	{
		app.MapPut("/products/{id:guid}/sale", async (Guid id, SetSalePriceRequest request, ISender sender) =>
				Results.Ok(await sender.Send(new SetSalePriceCommand(id, request.SalePrice, request.StartsAt, request.EndsAt))))
			.RequireAuthorization(EShopPolicies.Admin)
			.WithName("SetSalePrice")
			.WithSummary("Put a product on sale, now or between two dates (UTC)");

		app.MapDelete("/products/{id:guid}/sale", async (Guid id, ISender sender) =>
				Results.Ok(await sender.Send(new SetSalePriceCommand(id, null, null, null))))
			.RequireAuthorization(EShopPolicies.Admin)
			.WithName("EndSale")
			.WithSummary("End a product's sale");
	}
}
