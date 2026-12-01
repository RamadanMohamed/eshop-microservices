namespace Customer.Api.Models;

/// <summary>
/// Shop profile for a signed-in user. The account itself (password, login) lives in the
/// Identity service; the document Id is that user's id, which is the CustomerId everywhere else.
/// </summary>
public class CustomerProfile
{
	public Guid Id { get; set; }
	public string UserName { get; set; } = default!;
	public string Email { get; set; } = default!;
	public string FirstName { get; set; } = string.Empty;
	public string LastName { get; set; } = string.Empty;
	public string? Phone { get; set; }
	public bool MarketingOptIn { get; set; }
	public List<CustomerAddress> Addresses { get; set; } = new();
	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
	public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

	public string FullName => $"{FirstName} {LastName}".Trim();
}

public class CustomerAddress
{
	public Guid Id { get; set; } = Guid.NewGuid();
	public string Label { get; set; } = "Home";
	public string FirstName { get; set; } = default!;
	public string LastName { get; set; } = default!;
	public string AddressLine { get; set; } = default!;
	public string Country { get; set; } = default!;
	public string State { get; set; } = default!;
	public string ZipCode { get; set; } = default!;
	public bool IsDefault { get; set; }
}

/// <summary>Saved-for-later products. The document Id is the CustomerId.</summary>
public class Wishlist
{
	public Guid Id { get; set; }
	public List<WishlistItem> Items { get; set; } = new();
}

public class WishlistItem
{
	public Guid ProductId { get; set; }
	public string ProductName { get; set; } = default!;
	public decimal Price { get; set; }
	public string? ImageFile { get; set; }
	public DateTime AddedAt { get; set; } = DateTime.UtcNow;
}
