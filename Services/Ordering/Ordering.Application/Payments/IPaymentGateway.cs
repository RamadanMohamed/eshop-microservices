namespace Ordering.Application.Payments;

public record PaymentResult(bool Succeeded, string? TransactionId, string? FailureReason)
{
	public static PaymentResult Success(string transactionId) => new(true, transactionId, null);
	public static PaymentResult Failure(string reason) => new(false, null, reason);
}

/// <summary>Payment provider. Infrastructure supplies a simulated one.</summary>
public interface IPaymentGateway
{
	Task<PaymentResult> ChargeAsync(Guid orderId, decimal amount, string cardNumber, CancellationToken cancellationToken);
	Task<PaymentResult> RefundAsync(string transactionId, decimal amount, CancellationToken cancellationToken);
}
