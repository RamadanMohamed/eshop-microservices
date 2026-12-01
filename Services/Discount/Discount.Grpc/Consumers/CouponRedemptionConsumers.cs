using BuildingBlocks.Messaging.Events;
using Discount.Grpc.Data;
using Discount.Grpc.Models;
using Discount.Grpc.Services;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace Discount.Grpc.Consumers
{
	/// <summary>A paid order used a coupon code: count the use (once per order).</summary>
	public class OrderPaidConsumer(DiscountContext db, ILogger<OrderPaidConsumer> logger) : IConsumer<OrderPaidEvent>
	{
		public async Task Consume(ConsumeContext<OrderPaidEvent> context)
		{
			var message = context.Message;
			if (string.IsNullOrWhiteSpace(message.CouponCode))
				return;

			if (await db.CouponRedemptions.AnyAsync(r => r.OrderId == message.OrderId))
				return; // duplicate message

			var code = CouponCodeEvaluator.Normalize(message.CouponCode);
			var coupon = await db.CouponCodes.FirstOrDefaultAsync(c => c.Code == code);
			if (coupon is null)
			{
				logger.LogWarning("Order {OrderId} was paid with unknown coupon code {Code}", message.OrderId, code);
				return;
			}

			coupon.UsedCount++;
			db.CouponRedemptions.Add(new CouponRedemption
			{
				CouponCodeId = coupon.Id,
				OrderId = message.OrderId,
				CustomerId = message.CustomerId,
				DiscountAmount = message.CouponDiscount,
				RedeemedAt = DateTime.UtcNow
			});
			await db.SaveChangesAsync(); // unique OrderId index rejects a concurrent duplicate
			logger.LogInformation("Coupon code {Code} used by order {OrderId} ({Used} uses)", code, message.OrderId, coupon.UsedCount);
		}
	}

	/// <summary>A paid order was cancelled: give its coupon use back.</summary>
	public class OrderCancelledConsumer(DiscountContext db, ILogger<OrderCancelledConsumer> logger) : IConsumer<OrderCancelledEvent>
	{
		public async Task Consume(ConsumeContext<OrderCancelledEvent> context)
		{
			var redemption = await db.CouponRedemptions
				.FirstOrDefaultAsync(r => r.OrderId == context.Message.OrderId && r.ReleasedAt == null);
			if (redemption is null)
				return;

			var coupon = await db.CouponCodes.FindAsync(redemption.CouponCodeId);
			if (coupon is not null && coupon.UsedCount > 0)
				coupon.UsedCount--;

			redemption.ReleasedAt = DateTime.UtcNow;
			await db.SaveChangesAsync();
			logger.LogInformation("Coupon use released for cancelled order {OrderId}", context.Message.OrderId);
		}
	}
}
