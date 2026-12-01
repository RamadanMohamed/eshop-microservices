using Shopping.Web.Models.Review;

namespace Shopping.Web.Services;

public interface IReviewService
{
    [Get("/review-service/reviews/product/{productId}")]
    Task<ProductReviewsResponse> GetProductReviews(Guid productId, int? pageNumber = 1, int? pageSize = 10, string? sort = null);

    [Get("/review-service/reviews/product/{productId}/can-review")]
    Task<CanReviewResponse> CanReview(Guid productId);

    [Post("/review-service/reviews")]
    Task<ReviewModel> SaveReview(SaveReviewRequest review);

    [Delete("/review-service/reviews/{reviewId}")]
    Task DeleteReview(string reviewId);
}
