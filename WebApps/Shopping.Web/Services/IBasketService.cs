using Shopping.Web.Models.Shipping;
using System.Net;

namespace Shopping.Web.Services;

public interface IBasketService
{
    [Get("/basket-service/basket/{userName}")]
    Task<GetBasketResponse> GetBasket(string userName);

    [Post("/basket-service/basket")]
    Task<StoreBasketResponse> StoreBasket(StoreBasketRequest request);

    [Delete("/basket-service/basket/{userName}")]
    Task<DeleteBasketResponse> DeleteBasket(string userName);

    [Post("/basket-service/basket/checkout")]
    Task<CheckoutBasketResponse> CheckoutBasket(CheckoutBasketRequest request);

    [Post("/basket-service/basket/{userName}/coupon")]
    Task<ApplyCouponResponse> ApplyCoupon(string userName, ApplyCouponRequest request);

    [Delete("/basket-service/basket/{userName}/coupon")]
    Task<RemoveCouponResponse> RemoveCoupon(string userName);

    [Get("/basket-service/basket/{userName}/checkout-summary")]
    Task<CheckoutTotalsModel> GetCheckoutSummary(string userName, string country, string state, string? shippingMethod = null);

    /// <summary>The signed-in user's basket, or a new empty one.</summary>
    public async Task<ShoppingCartModel> LoadUserBasket(string userName)
    {
        try
        {
            var getBasketResponse = await GetBasket(userName);
            return getBasketResponse.Cart;
        }
        catch (ApiException apiException) when (apiException.StatusCode == HttpStatusCode.NotFound)
        {
            return new ShoppingCartModel
            {
                UserName = userName,
                Items = []
            };
        }
    }
}
