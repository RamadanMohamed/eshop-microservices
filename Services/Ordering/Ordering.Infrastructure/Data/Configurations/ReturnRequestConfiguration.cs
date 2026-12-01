using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ordering.Domain.Models;
using Ordering.Domain.ValueObjects;

namespace Ordering.Infrastructure.Data.Configurations;

public class ReturnRequestConfiguration : IEntityTypeConfiguration<ReturnRequest>
{
	public void Configure(EntityTypeBuilder<ReturnRequest> builder)
	{
		builder.HasKey(r => r.Id);
		builder.Property(r => r.Id).ValueGeneratedNever();

		builder.Property(r => r.OrderId)
			   .HasConversion(id => id.Value, value => OrderId.Of(value));
		builder.HasOne<Order>()
			   .WithMany()
			   .HasForeignKey(r => r.OrderId)
			   .OnDelete(DeleteBehavior.Cascade);
		builder.HasIndex(r => r.OrderId);

		builder.Property(r => r.CustomerId)
			   .HasConversion(id => id.Value, value => CoustomerId.Of(value));
		builder.HasIndex(r => r.CustomerId);

		builder.Property(r => r.Status)
			   .HasConversion<string>()
			   .HasMaxLength(20);

		builder.Property(r => r.CustomerEmail).HasMaxLength(100);
		builder.Property(r => r.CustomerName).HasMaxLength(100);
		builder.Property(r => r.Reason).HasMaxLength(500).IsRequired();
		builder.Property(r => r.RejectionReason).HasMaxLength(500);
		builder.Property(r => r.RefundTransactionId).HasMaxLength(100);
		builder.Property(r => r.RefundAmount).HasPrecision(18, 2);

		builder.HasMany(r => r.Items)
			   .WithOne()
			   .HasForeignKey(i => i.ReturnRequestId)
			   .OnDelete(DeleteBehavior.Cascade);
	}
}

public class ReturnItemConfiguration : IEntityTypeConfiguration<ReturnItem>
{
	public void Configure(EntityTypeBuilder<ReturnItem> builder)
	{
		builder.HasKey(i => i.Id);
		builder.Property(i => i.Id).ValueGeneratedNever();
		builder.Property(i => i.ProductId)
			   .HasConversion(id => id.Value, value => ProductId.Of(value));
		builder.Property(i => i.UnitRefund).HasPrecision(18, 2);
	}
}
