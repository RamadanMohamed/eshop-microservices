namespace Shopping.Web.Models.Loyalty;

public enum LoyaltyTier
{
    Bronze = 1,
    Silver = 2,
    Gold = 3
}

public enum LoyaltyTransactionType
{
    Earned = 1,
    Redeemed = 2,
    RedemptionRefunded = 3,
    Reversed = 4,
    Adjusted = 5
}

public record LoyaltyAccountModel(Guid CustomerId, int PointsBalance, int LifetimePoints, LoyaltyTier Tier,
                                  decimal PointsValue, int PointsToNextTier, decimal EarnMultiplier);

public record LoyaltyTransactionModel(string Id, Guid CustomerId, Guid? OrderId, LoyaltyTransactionType Type,
                                      int Points, string Description, DateTime CreatedAt);

public record GetLoyaltyAccountResponse(LoyaltyAccountModel Account);
public record GetLoyaltyTransactionsResponse(IEnumerable<LoyaltyTransactionModel> Transactions);

public class LoyaltyPageModel
{
    public LoyaltyAccountModel Account { get; set; } = default!;
    public IEnumerable<LoyaltyTransactionModel> Transactions { get; set; } = [];
}
