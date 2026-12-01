using MassTransit;

namespace Ordering.Application.Orders.Saga;

/// <summary>Saga instance stored in the Ordering database (table OrderSagaState). CorrelationId = OrderId.</summary>
public class OrderState : SagaStateMachineInstance
{
	public Guid CorrelationId { get; set; }
	public string CurrentState { get; set; } = default!;

	public Guid CustomerId { get; set; }
	public decimal Amount { get; set; }
	public int LoyaltyPoints { get; set; }
	public bool PointsRedeemed { get; set; }
	public string? PaymentTransactionId { get; set; }
	public string? FailureReason { get; set; }

	/// <summary>Result of the last cancel attempt (false if the order had already shipped).</summary>
	public bool CancellationAccepted { get; set; }

	public DateTime CreatedAt { get; set; }
	public DateTime UpdatedAt { get; set; }
}
