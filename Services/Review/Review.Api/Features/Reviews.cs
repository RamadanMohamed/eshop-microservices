using BuildingBlocks.Exceptions;
using BuildingBlocks.Marten.Outbox;
using BuildingBlocks.Messaging.Events;
using Marten.Pagination;
using MassTransit;

namespace Review.Api.Features;

public record RatingSummary(Guid ProductId, double AverageRating, int ReviewCount, Dictionary<int, int> Distribution);

public static class RatingCalculator
{
	/// <summary>
	/// Recalculates a product's rating including the change pending in <paramref name="session"/>
	/// (one transaction), and queues ProductRatingChanged for Catalog.
	/// </summary>
	public static async Task PublishNewRating(IDocumentSession session, ProductReview changed, CancellationToken ct)
	{
		var others = await session.Query<ProductReview>()
			.Where(r => r.ProductId == changed.ProductId && r.Status == ReviewStatus.Published && r.Id != changed.Id)
			.Select(r => r.Rating)
			.ToListAsync(ct);

		var ratings = others.ToList();
		if (changed.Status == ReviewStatus.Published)
			ratings.Add(changed.Rating);

		session.PublishToOutbox(new ProductRatingChangedEvent
		{
			ProductId = changed.ProductId,
			AverageRating = ratings.Count == 0 ? 0 : Math.Round(ratings.Average(), 2),
			ReviewCount = ratings.Count
		});
	}

	public static async Task<RatingSummary> Summary(IQuerySession session, Guid productId, CancellationToken ct)
	{
		var ratings = await session.Query<ProductReview>()
			.Where(r => r.ProductId == productId && r.Status == ReviewStatus.Published)
			.Select(r => r.Rating)
			.ToListAsync(ct);

		var distribution = Enumerable.Range(1, 5).ToDictionary(star => star, star => ratings.Count(r => r == star));
		return new RatingSummary(productId, ratings.Count == 0 ? 0 : Math.Round(ratings.Average(), 2), ratings.Count, distribution);
	}
}

// ── Verified purchases come from delivered orders ───────────────────────────
public class OrderDeliveredConsumer(IDocumentSession session) : IConsumer<OrderDeliveredEvent>
{
	public async Task Consume(ConsumeContext<OrderDeliveredEvent> context)
	{
		var message = context.Message;
		foreach (var item in message.Items.DistinctBy(i => i.ProductId))
		{
			// Store (upsert) keeps this idempotent
			session.Store(new VerifiedPurchase
			{
				Id = ProductReview.IdFor(item.ProductId, message.CustomerId),
				ProductId = item.ProductId,
				CustomerId = message.CustomerId,
				OrderId = message.OrderId,
				DeliveredAt = DateTime.UtcNow
			});
		}
		await session.SaveChangesAsync(context.CancellationToken);
	}
}

// ── Write or edit my review ─────────────────────────────────────────────────
public record ReviewRequest(Guid ProductId, int Rating, string Title, string? Body);
public record SaveReviewCommand(ReviewRequest Review) : ICommand<ProductReview>;

public class SaveReviewValidator : AbstractValidator<SaveReviewCommand>
{
	public SaveReviewValidator()
	{
		RuleFor(x => x.Review.ProductId).NotEmpty();
		RuleFor(x => x.Review.Rating).InclusiveBetween(1, 5);
		RuleFor(x => x.Review.Title).NotEmpty().MaximumLength(120);
		RuleFor(x => x.Review.Body).MaximumLength(4000);
	}
}

public class SaveReviewHandler(IDocumentSession session, ICurrentUser user) : ICommandHandler<SaveReviewCommand, ProductReview>
{
	public async Task<ProductReview> Handle(SaveReviewCommand command, CancellationToken ct)
	{
		var request = command.Review;
		var id = ProductReview.IdFor(request.ProductId, user.UserId);

		if (await session.LoadAsync<VerifiedPurchase>(id, ct) is null)
			throw new BadRequestException("Only customers who received this product can review it.");

		var review = await session.LoadAsync<ProductReview>(id, ct);
		if (review?.Status == ReviewStatus.Hidden)
			throw new BadRequestException("This review was removed by a moderator and can't be edited.");

		review ??= new ProductReview { Id = id, ProductId = request.ProductId, CustomerId = user.UserId };
		review.CustomerName = string.IsNullOrWhiteSpace(user.FullName) ? user.UserName : user.FullName!;
		review.Rating = request.Rating;
		review.Title = request.Title.Trim();
		review.Body = request.Body?.Trim() ?? string.Empty;
		review.UpdatedAt = DateTime.UtcNow;

		session.Store(review);
		await RatingCalculator.PublishNewRating(session, review, ct);
		await session.SaveChangesAsync(ct);
		return review;
	}
}

// ── Delete (author) or hide/show (moderator) ────────────────────────────────
public record DeleteReviewCommand(string ReviewId) : ICommand<bool>;

public class DeleteReviewHandler(IDocumentSession session, ICurrentUser user) : ICommandHandler<DeleteReviewCommand, bool>
{
	public async Task<bool> Handle(DeleteReviewCommand command, CancellationToken ct)
	{
		var review = await session.LoadAsync<ProductReview>(command.ReviewId, ct)
			?? throw new NotFoundException("Review", command.ReviewId);
		user.EnsureCanAccess(review.CustomerId);

		session.Delete(review);
		review.Status = ReviewStatus.Hidden; // excluded from the recalculated rating
		await RatingCalculator.PublishNewRating(session, review, ct);
		await session.SaveChangesAsync(ct);
		return true;
	}
}

public record ModerateReviewCommand(string ReviewId, bool Hide, string? Note) : ICommand<ProductReview>;

public class ModerateReviewHandler(IDocumentSession session) : ICommandHandler<ModerateReviewCommand, ProductReview>
{
	public async Task<ProductReview> Handle(ModerateReviewCommand command, CancellationToken ct)
	{
		var review = await session.LoadAsync<ProductReview>(command.ReviewId, ct)
			?? throw new NotFoundException("Review", command.ReviewId);

		review.Status = command.Hide ? ReviewStatus.Hidden : ReviewStatus.Published;
		review.ModerationNote = command.Note;
		review.UpdatedAt = DateTime.UtcNow;
		session.Store(review);
		await RatingCalculator.PublishNewRating(session, review, ct);
		await session.SaveChangesAsync(ct);
		return review;
	}
}

// ── Endpoints ───────────────────────────────────────────────────────────────
public record ModerationRequest(string? Note);

public class ReviewEndpoints : ICarterModule
{
	public void AddRoutes(IEndpointRouteBuilder app)
	{
		var group = app.MapGroup("/reviews").WithTags("Reviews");

		group.MapGet("/product/{productId:guid}", async (Guid productId, int? pageNumber, int? pageSize, string? sort,
														  IQuerySession session, CancellationToken ct) =>
		{
			IQueryable<ProductReview> query = session.Query<ProductReview>()
				.Where(r => r.ProductId == productId && r.Status == ReviewStatus.Published);
			query = sort switch
			{
				"highest" => query.OrderByDescending(r => r.Rating).ThenByDescending(r => r.CreatedAt),
				"lowest" => query.OrderBy(r => r.Rating).ThenByDescending(r => r.CreatedAt),
				_ => query.OrderByDescending(r => r.CreatedAt)
			};
			var page = await query.ToPagedListAsync(Math.Max(1, pageNumber ?? 1), Math.Clamp(pageSize ?? 10, 1, 50), ct);
			var summary = await RatingCalculator.Summary(session, productId, ct);
			return Results.Ok(new { Summary = summary, Reviews = page.ToList(), TotalCount = page.TotalItemCount });
		}).AllowAnonymous().WithSummary("Published reviews and rating summary for a product");

		group.MapGet("/product/{productId:guid}/summary", async (Guid productId, IQuerySession session, CancellationToken ct) =>
			Results.Ok(await RatingCalculator.Summary(session, productId, ct))).AllowAnonymous();

		group.MapGet("/product/{productId:guid}/can-review", async (Guid productId, IQuerySession session, ICurrentUser user, CancellationToken ct) =>
		{
			var id = ProductReview.IdFor(productId, user.UserId);
			var verified = await session.LoadAsync<VerifiedPurchase>(id, ct) is not null;
			var existing = await session.LoadAsync<ProductReview>(id, ct);
			return Results.Ok(new { CanReview = verified && existing?.Status != ReviewStatus.Hidden, ExistingReview = existing });
		}).WithSummary("Whether the signed-in customer can review this product");

		group.MapGet("/me", async (IQuerySession session, ICurrentUser user, CancellationToken ct) =>
			Results.Ok(await session.Query<ProductReview>()
				.Where(r => r.CustomerId == user.UserId)
				.OrderByDescending(r => r.CreatedAt)
				.ToListAsync(ct)));

		group.MapPost("/", async (ReviewRequest request, ISender sender) =>
			Results.Ok(await sender.Send(new SaveReviewCommand(request))))
			.WithSummary("Write or update my review (verified buyers only)");

		group.MapDelete("/{reviewId}", async (string reviewId, ISender sender) =>
			Results.Ok(await sender.Send(new DeleteReviewCommand(reviewId))));

		// Moderation
		group.MapGet("/", async (ReviewStatus? status, int? take, IQuerySession session, CancellationToken ct) =>
		{
			IQueryable<ProductReview> query = session.Query<ProductReview>();
			if (status is not null)
				query = query.Where(r => r.Status == status);
			return Results.Ok(await query.OrderByDescending(r => r.CreatedAt).Take(Math.Clamp(take ?? 50, 1, 500)).ToListAsync(ct));
		}).RequireAuthorization(EShopPolicies.Admin);

		group.MapPost("/{reviewId}/hide", async (string reviewId, ModerationRequest request, ISender sender) =>
			Results.Ok(await sender.Send(new ModerateReviewCommand(reviewId, true, request.Note))))
			.RequireAuthorization(EShopPolicies.Admin);

		group.MapPost("/{reviewId}/show", async (string reviewId, ISender sender) =>
			Results.Ok(await sender.Send(new ModerateReviewCommand(reviewId, false, null))))
			.RequireAuthorization(EShopPolicies.Admin);
	}
}
