namespace Shopping.Web.Models.Review;

public enum ReviewStatus
{
    Published = 1,
    Hidden = 2
}

public record ReviewModel(string Id, Guid ProductId, Guid CustomerId, string CustomerName, int Rating, string Title,
                          string Body, ReviewStatus Status, string? ModerationNote, DateTime CreatedAt, DateTime UpdatedAt);

public record RatingSummaryModel(Guid ProductId, double AverageRating, int ReviewCount, Dictionary<int, int> Distribution);

public record ProductReviewsResponse(RatingSummaryModel Summary, List<ReviewModel> Reviews, long TotalCount);

public record CanReviewResponse(bool CanReview, ReviewModel? ExistingReview);

public record SaveReviewRequest(Guid ProductId, int Rating, string Title, string? Body);

public record ModerationRequest(string? Note);
