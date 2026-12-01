using BuildingBlocks.Exceptions;

namespace Loyalty.Api.Services;

/// <summary>
/// Every balance change goes through here: the account and its transaction record are
/// saved in one Marten session. Order-related changes use a deterministic transaction
/// Id, so a duplicate message is detected and ignored.
/// </summary>
public class LoyaltyService(IDocumentSession session, ILogger<LoyaltyService> logger)
{
	public async Task<LoyaltyAccount> GetOrCreateAccount(Guid customerId, CancellationToken ct)
	{
		var account = await session.LoadAsync<LoyaltyAccount>(customerId, ct);
		if (account is not null)
			return account;

		account = new LoyaltyAccount { Id = customerId };
		session.Store(account);
		return account;
	}

	public async Task EarnForOrder(Guid orderId, Guid customerId, decimal orderAmount, CancellationToken ct)
	{
		var id = LoyaltyRules.TransactionId(orderId, LoyaltyTransactionType.Earned);
		if (await AlreadyApplied(id, ct))
			return;

		var account = await GetOrCreateAccount(customerId, ct);
		var points = LoyaltyRules.PointsFor(orderAmount, account.Tier);
		if (points <= 0)
			return;

		account.PointsBalance += points;
		account.LifetimePoints += points;
		await Save(account, new LoyaltyTransaction
		{
			Id = id,
			CustomerId = customerId,
			OrderId = orderId,
			Type = LoyaltyTransactionType.Earned,
			Points = points,
			OrderAmount = orderAmount,
			Description = $"Earned on order {orderId}"
		}, ct);
	}

	/// <returns>null on success, otherwise the reason the redemption was refused.</returns>
	public async Task<string?> Redeem(Guid orderId, Guid customerId, int points, CancellationToken ct)
	{
		var id = LoyaltyRules.TransactionId(orderId, LoyaltyTransactionType.Redeemed);
		if (await AlreadyApplied(id, ct))
			return null;

		if (points < LoyaltyRules.MinimumRedemption)
			return $"At least {LoyaltyRules.MinimumRedemption} points must be redeemed.";

		var account = await session.LoadAsync<LoyaltyAccount>(customerId, ct);
		if (account is null || account.PointsBalance < points)
			return $"Not enough loyalty points: {account?.PointsBalance ?? 0} available, {points} requested.";

		account.PointsBalance -= points;
		await Save(account, new LoyaltyTransaction
		{
			Id = id,
			CustomerId = customerId,
			OrderId = orderId,
			Type = LoyaltyTransactionType.Redeemed,
			Points = -points,
			Description = $"Redeemed on order {orderId}"
		}, ct);
		return null;
	}

	public async Task RefundRedemption(Guid orderId, Guid customerId, CancellationToken ct)
	{
		var redeemed = await session.LoadAsync<LoyaltyTransaction>(
			LoyaltyRules.TransactionId(orderId, LoyaltyTransactionType.Redeemed), ct);
		if (redeemed is null)
			return; // nothing was spent

		var id = LoyaltyRules.TransactionId(orderId, LoyaltyTransactionType.RedemptionRefunded);
		if (await AlreadyApplied(id, ct))
			return;

		var account = await GetOrCreateAccount(customerId, ct);
		var points = -redeemed.Points;
		account.PointsBalance += points;
		await Save(account, new LoyaltyTransaction
		{
			Id = id,
			CustomerId = customerId,
			OrderId = orderId,
			Type = LoyaltyTransactionType.RedemptionRefunded,
			Points = points,
			Description = $"Points returned for order {orderId}"
		}, ct);
	}

	/// <summary>Take back the share of earned points that matches the refunded amount.</summary>
	public async Task ReverseForReturn(Guid returnId, Guid orderId, Guid customerId, decimal refundAmount, CancellationToken ct)
	{
		var id = LoyaltyRules.TransactionId(returnId, LoyaltyTransactionType.Reversed);
		if (await AlreadyApplied(id, ct))
			return;

		var earned = await session.LoadAsync<LoyaltyTransaction>(
			LoyaltyRules.TransactionId(orderId, LoyaltyTransactionType.Earned), ct);
		if (earned is null || earned.OrderAmount is null or <= 0)
			return; // no points were earned on this order

		var share = Math.Min(1m, refundAmount / earned.OrderAmount.Value);
		var points = (int)Math.Round(earned.Points * share, MidpointRounding.AwayFromZero);
		if (points <= 0)
			return;

		var account = await GetOrCreateAccount(customerId, ct);
		account.PointsBalance -= points;              // may go negative if already spent
		account.LifetimePoints = Math.Max(0, account.LifetimePoints - points);
		await Save(account, new LoyaltyTransaction
		{
			Id = id,
			CustomerId = customerId,
			OrderId = orderId,
			Type = LoyaltyTransactionType.Reversed,
			Points = -points,
			Description = $"Reversed for return {returnId}"
		}, ct);
	}

	public async Task<LoyaltyAccount> Adjust(Guid customerId, int points, string reason, CancellationToken ct)
	{
		var account = await GetOrCreateAccount(customerId, ct);
		if (account.PointsBalance + points < 0)
			throw new BadRequestException($"Adjustment would make the balance negative ({account.PointsBalance} available).");

		account.PointsBalance += points;
		if (points > 0)
			account.LifetimePoints += points;

		await Save(account, new LoyaltyTransaction
		{
			Id = $"adjust:{Guid.NewGuid()}",
			CustomerId = customerId,
			Type = LoyaltyTransactionType.Adjusted,
			Points = points,
			Description = reason
		}, ct);
		return account;
	}

	private async Task<bool> AlreadyApplied(string transactionId, CancellationToken ct) =>
		await session.LoadAsync<LoyaltyTransaction>(transactionId, ct) is not null;

	private async Task Save(LoyaltyAccount account, LoyaltyTransaction transaction, CancellationToken ct)
	{
		account.UpdatedAt = DateTime.UtcNow;
		session.Store(account);
		session.Insert(transaction); // Insert fails on a duplicate Id: last line of defence against double-apply
		await session.SaveChangesAsync(ct);
		logger.LogInformation("Loyalty {Type} {Points} points for customer {CustomerId} (balance {Balance})",
			transaction.Type, transaction.Points, account.Id, account.PointsBalance);
	}
}
