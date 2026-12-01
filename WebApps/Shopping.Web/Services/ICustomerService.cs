using Shopping.Web.Models.Customer;

namespace Shopping.Web.Services;

public interface ICustomerService
{
    [Get("/customer-service/customers/me")]
    Task<CustomerProfileModel> GetMyProfile();

    [Put("/customer-service/customers/me")]
    Task<CustomerProfileModel> UpdateMyProfile(UpdateProfileModel profile);

    [Post("/customer-service/customers/me/addresses")]
    Task<SavedAddressModel> AddAddress(CustomerAddressModel address);

    [Put("/customer-service/customers/me/addresses/{addressId}")]
    Task<SavedAddressModel> UpdateAddress(Guid addressId, CustomerAddressModel address);

    [Delete("/customer-service/customers/me/addresses/{addressId}")]
    Task DeleteAddress(Guid addressId);

    [Get("/customer-service/customers/me/wishlist")]
    Task<WishlistModel> GetWishlist();

    [Post("/customer-service/customers/me/wishlist/{productId}")]
    Task<WishlistModel> AddToWishlist(Guid productId);

    [Delete("/customer-service/customers/me/wishlist/{productId}")]
    Task<WishlistModel> RemoveFromWishlist(Guid productId);
}
