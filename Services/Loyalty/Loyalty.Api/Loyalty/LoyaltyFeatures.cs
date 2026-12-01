using Loyalty.Api.Services;

namespace Loyalty.Api.Loyalty;

public record LoyaltyAccountDto(Guid CustomerId, int PointsBalance, int LifetimePoints, LoyaltyTier Tier,
								decimal PointsValue, int PointsToNextTier, decimal EarnMultiplier);

public static class LoyaltyMapping
{
	public static LoyaltyAccountDto ToDto(this LoyaltyAccount account)
	{
		var toNext = account.Tier switch
		{
			LoyaltyTier.Bronze => LoyaltyRules.SilverThreshold - account.LifetimePoints,
			LoyaltyTier.Silver => LoyaltyRules.GoldThreshold - account.LifetimePoints,
			_ => 0
		};
		return new LoyaltyAccountDto(account.Id, account.PointsBalance, account.LifetimePoints, account.Tier,
			Math.Max(0, account.PointsBalance) * LoyaltyRules.PointValue, Math.Max(0, toNext),
			LoyaltyRules.Multiplier(account.Tier));
	}
}

// ── Balance (an account that doesn't exist yet reads as an empty Bronze account) ──
public record GetLoyaltyAccountQuery(Guid CustomerId) : IQuery<GetLoyaltyAccountResult>;
public record GetLoyaltyAccountResult(LoyaltyAccountDto Account);

public class GetLoyaltyAccountHandler(IQuerySession session) : IQueryHandler<GetLoyaltyAccountQuery, GetLoyaltyAccountResult>
{
	public async Task<GetLoyaltyAccountResult> Handle(GetLoyaltyAccountQuery query, CancellationToken ct)
	{
		var account = await session.LoadAsync<LoyaltyAccount>(query.CustomerId, ct)
			?? new LoyaltyAccount { Id = query.CustomerId };
		return new GetLoyaltyAccountResult(account.ToDto());
	}
}

// ── History ─────────────────────────────────────────────────────────────────
public record GetLoyaltyTransactionsQuery(Guid CustomerId, int Take = 50) : IQuery<GetLoyaltyTransactionsResult>;
public record GetLoyaltyTransactionsResult(IEnumerable<LoyaltyTransaction> Transactions);

public class GetLoyaltyTransactionsHandler(IQuerySession session)
	: IQueryHandler<GetLoyaltyTransactionsQuery, GetLoyaltyTransactionsResult>
{
	public async Task<GetLoyaltyTransactionsResult> Handle(GetLoyaltyTransactionsQuery query, CancellationToken ct)
	{
		var transactions = await session.Query<LoyaltyTransaction>()
			.Where(t => t.CustomerId == query.CustomerId)
			.OrderByDescending(t => t.CreatedAt)
			.Take(Math.Clamp(query.Take, 1, 500))
			.ToListAsync(ct);
		return new GetLoyaltyTransactionsResult(transactions);
	}
}

// ── Manual adjustment (support / goodwill) ──────────────────────────────────
public record AdjustPointsCommand(Guid CustomerId, int Points, string Reason) : ICommand<AdjustPointsResult>;
public record AdjustPointsResult(LoyaltyAccountDto Account);

public class AdjustPointsValidator : AbstractValidator<AdjustPointsCommand>
{
	public AdjustPointsValidator()
	{
		RuleFor(x => x.CustomerId).NotEmpty();
		RuleFor(x => x.Points).NotEqual(0).WithMessage("Points must not be zero");
		RuleFor(x => x.Reason).NotEmpty().MaximumLength(250);
	}
}

public class AdjustPointsHandler(LoyaltyService loyalty) : ICommandHandler<AdjustPointsCommand, AdjustPointsResult>
{
	public async Task<AdjustPointsResult> Handle(AdjustPointsCommand command, CancellationToken ct)
	{
		var account = await loyalty.Adjust(command.CustomerId, command.Points, command.Reason, ct);
		return new AdjustPointsResult(account.ToDto());
	}
}

// ── Endpoints ───────────────────────────────────────────────────────────────
public record AdjustPointsRequest(int Points, string Reason);

public class LoyaltyEndpoints : ICarterModule
{
	public void AddRoutes(IEndpointRouteBuilder app)
	{
		var group = app.MapGroup("/loyalty").WithTags("Loyalty");

		group.MapGet("/program", () => Results.Ok(new
			{
				LoyaltyRules.PointsPerCurrencyUnit,
				LoyaltyRules.PointValue,
				LoyaltyRules.MinimumRedemption,
				Tiers = new[]
				{
					new { Tier = LoyaltyTier.Bronze.ToString(), FromLifetimePoints = 0, Multiplier = LoyaltyRules.Multiplier(LoyaltyTier.Bronze) },
					new { Tier = LoyaltyTier.Silver.ToString(), FromLifetimePoints = LoyaltyRules.SilverThreshold, Multiplier = LoyaltyRules.Multiplier(LoyaltyTier.Silver) },
					new { Tier = LoyaltyTier.Gold.ToString(), FromLifetimePoints = LoyaltyRules.GoldThreshold, Multiplier = LoyaltyRules.Multiplier(LoyaltyTier.Gold) }
				}
			}))
			.AllowAnonymous()
			.WithName("GetLoyaltyProgram")
			.WithSummary("Earning, redemption and tier rules");

		group.MapGet("/{customerId:guid}", async (Guid customerId, ISender sender, BuildingBlocks.Security.ICurrentUser user) =>
			{
				user.EnsureCanAccess(customerId);
				return Results.Ok(await sender.Send(new GetLoyaltyAccountQuery(customerId)));
			})
			.WithName("GetLoyaltyAccount")
			.WithSummary("Points balance and tier");

		group.MapGet("/{customerId:guid}/transactions", async (Guid customerId, int? take, ISender sender, BuildingBlocks.Security.ICurrentUser user) =>
			{
				user.EnsureCanAccess(customerId);
				return Results.Ok(await sender.Send(new GetLoyaltyTransactionsQuery(customerId, take ?? 50)));
			})
			.WithName("GetLoyaltyTransactions")
			.WithSummary("Points history");

		group.MapPost("/{customerId:guid}/adjust", async (Guid customerId, AdjustPointsRequest request, ISender sender) =>
				Results.Ok(await sender.Send(new AdjustPointsCommand(customerId, request.Points, request.Reason))))
			.RequireAuthorization(BuildingBlocks.Security.EShopPolicies.Admin)
			.WithName("AdjustLoyaltyPoints")
			.WithSummary("Add or remove points manually");
	}
}
