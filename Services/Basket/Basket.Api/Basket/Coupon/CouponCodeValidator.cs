using Discount.Grpc;

namespace Basket.Api.Basket.Coupon
{
	public record CouponCheck(bool IsValid, string Code, decimal DiscountAmount, string Message);

	/// <summary>Asks the Discount service whether a coupon code applies to a basket total.</summary>
	public class CouponCodeValidator(DiscountProtoService.DiscountProtoServiceClient discountClient)
	{
		public async Task<CouponCheck> Check(string code, decimal subTotal, CancellationToken cancellationToken)
		{
			var response = await discountClient.ValidateCouponCodeAsync(new ValidateCouponCodeRequest
			{
				Code = code,
				OrderTotal = (double)subTotal
			}, cancellationToken: cancellationToken);

			return new CouponCheck(response.IsValid, response.Code,
								   Math.Round((decimal)response.DiscountAmount, 2), response.Message);
		}
	}
}
