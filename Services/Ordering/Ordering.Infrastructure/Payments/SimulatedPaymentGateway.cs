using Microsoft.Extensions.Logging;
using Ordering.Application.Payments;

namespace Ordering.Infrastructure.Payments;

/// <summary>
/// Stand-in for a real payment provider, so the success and failure paths can be tested.
///  - A card number ending in 0000 is declined.
///  - A single charge above 10,000 is declined (over the limit).
///  - Everything else is approved.
/// </summary>
public class SimulatedPaymentGateway(ILogger<SimulatedPaymentGateway> logger) : IPaymentGateway
{
	private const decimal ChargeLimit = 10_000m;

	public Task<PaymentResult> ChargeAsync(Guid orderId, decimal amount, string cardNumber, CancellationToken cancellationToken)
	{
		var digits = new string((cardNumber ?? string.Empty).Where(char.IsDigit).ToArray());

		PaymentResult result;
		if (digits.Length < 4)
			result = PaymentResult.Failure("Invalid card number.");
		else if (digits.EndsWith("0000"))
			result = PaymentResult.Failure("Card declined by issuer.");
		else if (amount > ChargeLimit)
			result = PaymentResult.Failure($"Amount exceeds the {ChargeLimit:0} limit.");
		else
			result = PaymentResult.Success($"PAY-{Guid.NewGuid():N}");

		logger.LogInformation("[Simulated payment] Charge {Amount} for order {OrderId} on card ****{Last4}: {Outcome}",
			amount, orderId, digits.Length >= 4 ? digits[^4..] : "????", result.Succeeded ? result.TransactionId : result.FailureReason);
		return Task.FromResult(result);
	}

	public Task<PaymentResult> RefundAsync(string transactionId, decimal amount, CancellationToken cancellationToken)
	{
		var result = string.IsNullOrWhiteSpace(transactionId)
			? PaymentResult.Failure("No payment to refund.")
			: PaymentResult.Success($"REF-{Guid.NewGuid():N}");

		logger.LogInformation("[Simulated payment] Refund {Amount} of {TransactionId}: {Outcome}",
			amount, transactionId, result.Succeeded ? result.TransactionId : result.FailureReason);
		return Task.FromResult(result);
	}
}
