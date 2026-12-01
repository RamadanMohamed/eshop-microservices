using Shopping.Web.Models.Loyalty;

namespace Shopping.Web.Services;

public interface ILoyaltyService
{
    [Get("/loyalty-service/loyalty/{customerId}")]
    Task<GetLoyaltyAccountResponse> GetAccount(Guid customerId);

    [Get("/loyalty-service/loyalty/{customerId}/transactions")]
    Task<GetLoyaltyTransactionsResponse> GetTransactions(Guid customerId);
}
