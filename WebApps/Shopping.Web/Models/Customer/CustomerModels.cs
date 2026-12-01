using System.ComponentModel.DataAnnotations;

namespace Shopping.Web.Models.Customer;

public class CustomerProfileModel
{
    public Guid Id { get; set; }
    public string UserName { get; set; } = default!;
    public string Email { get; set; } = default!;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public bool MarketingOptIn { get; set; }
    public List<SavedAddressModel> Addresses { get; set; } = new();
    public DateTime CreatedAt { get; set; }
}

public class SavedAddressModel : CustomerAddressModel
{
    public Guid Id { get; set; }
}

public class CustomerAddressModel
{
    [Required, StringLength(30)] public string Label { get; set; } = "Home";
    [Required, StringLength(50)] public string FirstName { get; set; } = default!;
    [Required, StringLength(50)] public string LastName { get; set; } = default!;
    [Required, StringLength(180)] public string AddressLine { get; set; } = default!;
    [Required] public string Country { get; set; } = default!;
    [Required] public string State { get; set; } = default!;
    [Required, StringLength(5)] public string ZipCode { get; set; } = default!;
    public bool IsDefault { get; set; }
}

public class UpdateProfileModel
{
    [Required, StringLength(50)] public string FirstName { get; set; } = default!;
    [Required, StringLength(50)] public string LastName { get; set; } = default!;
    [StringLength(30)] public string? Phone { get; set; }
    public bool MarketingOptIn { get; set; }
}

public class WishlistModel
{
    public Guid Id { get; set; }
    public List<WishlistItemModel> Items { get; set; } = new();
}

public class WishlistItemModel
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public decimal Price { get; set; }
    public string? ImageFile { get; set; }
    public DateTime AddedAt { get; set; }
}
