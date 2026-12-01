namespace Review.Api.Models;

public enum ReviewStatus
{
	Published = 1,
	Hidden = 2   // removed by a moderator
}

/// <summary>
/// A customer's review of a product. The Id is "{productId}:{customerId}", so each
/// customer can review a product once (and edit that review).
/// </summary>
public class ProductReview
{
	public string Id { get; set; } = default!;
	public Guid ProductId { get; set; }
	public Guid CustomerId { get; set; }
	public string CustomerName { get; set; } = default!;
	public int Rating { get; set; }
	public string Title { get; set; } = default!;
	public string Body { get; set; } = string.Empty;
	public ReviewStatus Status { get; set; } = ReviewStatus.Published;
	public string? ModerationNote { get; set; }
	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
	public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

	public static string IdFor(Guid productId, Guid customerId) => $"{productId}:{customerId}";
}

/// <summary>Proof that a customer received a product (from a delivered order). Id = "{productId}:{customerId}".</summary>
public class VerifiedPurchase
{
	public string Id { get; set; } = default!;
	public Guid ProductId { get; set; }
	public Guid CustomerId { get; set; }
	public Guid OrderId { get; set; }
	public DateTime DeliveredAt { get; set; }
}
