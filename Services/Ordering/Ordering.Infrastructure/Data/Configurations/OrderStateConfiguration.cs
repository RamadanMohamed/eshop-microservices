using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ordering.Application.Orders.Saga;

namespace Ordering.Infrastructure.Data.Configurations;

/// <summary>Order saga instances (one row per order in progress, deleted when finished).</summary>
public class OrderStateConfiguration : IEntityTypeConfiguration<OrderState>
{
	public void Configure(EntityTypeBuilder<OrderState> builder)
	{
		builder.ToTable("OrderSagaState");
		builder.HasKey(s => s.CorrelationId);
		builder.Property(s => s.CorrelationId).ValueGeneratedNever();
		builder.Property(s => s.CurrentState).HasMaxLength(64).IsRequired();
		builder.Property(s => s.Amount).HasPrecision(18, 2);
		builder.Property(s => s.PaymentTransactionId).HasMaxLength(100);
		builder.Property(s => s.FailureReason).HasMaxLength(500);
	}
}
