using BuildingBlocks.Exceptions;

namespace Shipping.Api.Features;

// ── Quote: options and prices for an address and basket ─────────────────────
public record ShippingQuoteRequest(string Country, string State, decimal SubTotal, int ItemCount);
public record ShippingOption(string Code, string Name, decimal Cost, int MinDays, int MaxDays);
public record ShippingQuoteResponse(List<ShippingOption> Options);

public record GetShippingQuoteQuery(string Country, string State, decimal SubTotal, int ItemCount) : IQuery<ShippingQuoteResponse>;

public class GetShippingQuoteValidator : AbstractValidator<GetShippingQuoteQuery>
{
	public GetShippingQuoteValidator()
	{
		RuleFor(x => x.Country).NotEmpty();
		RuleFor(x => x.SubTotal).GreaterThanOrEqualTo(0);
		RuleFor(x => x.ItemCount).GreaterThan(0);
	}
}

public class GetShippingQuoteHandler(IQuerySession session) : IQueryHandler<GetShippingQuoteQuery, ShippingQuoteResponse>
{
	public async Task<ShippingQuoteResponse> Handle(GetShippingQuoteQuery query, CancellationToken ct)
	{
		var methods = await session.Query<ShippingMethod>().Where(m => m.IsActive).ToListAsync(ct);
		var options = methods
			.Where(m => m.Serves(query.Country))
			.OrderBy(m => m.SortOrder)
			.Select(m => new ShippingOption(m.Id, m.Name, m.CostFor(query.SubTotal, query.ItemCount), m.MinDays, m.MaxDays))
			.ToList();
		return new ShippingQuoteResponse(options);
	}
}

// ── Manage methods (staff) ──────────────────────────────────────────────────
public record ShippingMethodRequest(string Code, string Name, decimal BaseCost, decimal CostPerItem, decimal? FreeOverAmount,
									int MinDays, int MaxDays, List<string>? Countries, bool IsActive = true, int SortOrder = 0);

public record SaveShippingMethodCommand(ShippingMethodRequest Method, bool IsNew) : ICommand<ShippingMethod>;

public class SaveShippingMethodValidator : AbstractValidator<SaveShippingMethodCommand>
{
	public SaveShippingMethodValidator()
	{
		RuleFor(x => x.Method.Code).NotEmpty().MaximumLength(30).Matches("^[A-Z0-9_]+$")
			.WithMessage("Code must be upper-case letters, digits or _");
		RuleFor(x => x.Method.Name).NotEmpty().MaximumLength(100);
		RuleFor(x => x.Method.BaseCost).GreaterThanOrEqualTo(0);
		RuleFor(x => x.Method.CostPerItem).GreaterThanOrEqualTo(0);
		RuleFor(x => x.Method.MinDays).GreaterThanOrEqualTo(0);
		RuleFor(x => x.Method.MaxDays).GreaterThanOrEqualTo(x => x.Method.MinDays);
	}
}

public class SaveShippingMethodHandler(IDocumentSession session) : ICommandHandler<SaveShippingMethodCommand, ShippingMethod>
{
	public async Task<ShippingMethod> Handle(SaveShippingMethodCommand command, CancellationToken ct)
	{
		var request = command.Method;
		var existing = await session.LoadAsync<ShippingMethod>(request.Code, ct);
		if (command.IsNew && existing is not null)
			throw new BadRequestException($"Shipping method {request.Code} already exists.");
		if (!command.IsNew && existing is null)
			throw new NotFoundException("ShippingMethod", request.Code);

		var method = existing ?? new ShippingMethod { Id = request.Code };
		method.Name = request.Name;
		method.BaseCost = request.BaseCost;
		method.CostPerItem = request.CostPerItem;
		method.FreeOverAmount = request.FreeOverAmount;
		method.MinDays = request.MinDays;
		method.MaxDays = request.MaxDays;
		method.Countries = request.Countries ?? [];
		method.IsActive = request.IsActive;
		method.SortOrder = request.SortOrder;

		session.Store(method);
		await session.SaveChangesAsync(ct);
		return method;
	}
}

public class ShippingMethodEndpoints : ICarterModule
{
	public void AddRoutes(IEndpointRouteBuilder app)
	{
		app.MapPost("/shipping/quote", async (ShippingQuoteRequest request, ISender sender) =>
				Results.Ok(await sender.Send(new GetShippingQuoteQuery(request.Country, request.State, request.SubTotal, request.ItemCount))))
			.AllowAnonymous()
			.WithTags("Shipping")
			.WithName("GetShippingQuote")
			.WithSummary("Delivery options and prices for an address and basket");

		app.MapGet("/shipping/methods", async (IQuerySession session, ICurrentUser user, CancellationToken ct) =>
			{
				var methods = await session.Query<ShippingMethod>().OrderBy(m => m.SortOrder).ToListAsync(ct);
				return Results.Ok(user.IsAdmin ? methods : methods.Where(m => m.IsActive));
			})
			.AllowAnonymous()
			.WithTags("Shipping");

		var admin = app.MapGroup("/shipping/methods").WithTags("Shipping").RequireAuthorization(EShopPolicies.Admin);

		admin.MapPost("/", async (ShippingMethodRequest request, ISender sender) =>
			Results.Created($"/shipping/methods/{request.Code}", await sender.Send(new SaveShippingMethodCommand(request, IsNew: true))));

		admin.MapPut("/{code}", async (string code, ShippingMethodRequest request, ISender sender) =>
			Results.Ok(await sender.Send(new SaveShippingMethodCommand(request with { Code = code }, IsNew: false))));

		admin.MapDelete("/{code}", async (string code, IDocumentSession session, CancellationToken ct) =>
		{
			session.Delete<ShippingMethod>(code);
			await session.SaveChangesAsync(ct);
			return Results.NoContent();
		});
	}
}
