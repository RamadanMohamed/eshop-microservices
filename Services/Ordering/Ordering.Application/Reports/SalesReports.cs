using BuildingBlocks.CQRS;
using Microsoft.EntityFrameworkCore;
using Ordering.Application.Data;
using Ordering.Domain.Enums;
using Ordering.Domain.Models;

namespace Ordering.Application.Reports;

public record ReportPeriod(DateTime From, DateTime To)
{
	/// <summary>Defaults to the last 30 days; never more than a year.</summary>
	public static ReportPeriod Of(DateTime? from, DateTime? to)
	{
		var end = (to ?? DateTime.UtcNow).ToUniversalTime();
		var start = (from ?? end.AddDays(-30)).ToUniversalTime();
		if (start > end) (start, end) = (end, start);
		if (end - start > TimeSpan.FromDays(366)) start = end.AddDays(-366);
		return new ReportPeriod(start, end);
	}
}

internal static class Sold
{
	/// <summary>Orders that were paid for (whatever happened afterwards).</summary>
	public static readonly OrderStatus[] Statuses =
		[OrderStatus.Paid, OrderStatus.Shipped, OrderStatus.Completed, OrderStatus.PartiallyReturned, OrderStatus.Returned];
}

// ── Headline numbers ────────────────────────────────────────────────────────
public record DailyRevenue(DateOnly Day, int Orders, decimal Revenue);
public record SalesSummary(
	DateTime From, DateTime To,
	int OrdersPlaced, int OrdersPaid, int OrdersCancelled,
	Dictionary<string, int> OrdersByStatus,
	decimal GrossRevenue, decimal Refunds, decimal NetRevenue, decimal AverageOrderValue,
	decimal CouponDiscounts, decimal LoyaltyDiscounts, decimal ShippingCollected, decimal TaxCollected,
	int ReturnsRequested, int ReturnsCompleted,
	List<DailyRevenue> Daily);

public record GetSalesSummaryQuery(DateTime? From, DateTime? To) : IQuery<SalesSummary>;

public class GetSalesSummaryHandler(IApplicationDbContext db) : IQueryHandler<GetSalesSummaryQuery, SalesSummary>
{
	public async Task<SalesSummary> Handle(GetSalesSummaryQuery query, CancellationToken ct)
	{
		var period = ReportPeriod.Of(query.From, query.To);

		var orders = await db.Orders.AsNoTracking()
			.Where(o => o.CreatedAt >= period.From && o.CreatedAt <= period.To)
			.Select(o => new { o.Status, o.CreatedAt, o.TotalPrice, o.CouponDiscount, o.LoyaltyDiscount, o.ShippingCost, o.TaxAmount })
			.ToListAsync(ct);

		var returns = await db.ReturnRequests.AsNoTracking()
			.Where(r => r.RequestedAt >= period.From && r.RequestedAt <= period.To)
			.Select(r => new { r.Status, r.RefundAmount })
			.ToListAsync(ct);

		var paid = orders.Where(o => Sold.Statuses.Contains(o.Status)).ToList();
		var gross = paid.Sum(o => o.TotalPrice);
		var refunds = returns.Where(r => r.Status == ReturnStatus.Completed).Sum(r => r.RefundAmount);

		var daily = paid
			.GroupBy(o => DateOnly.FromDateTime(o.CreatedAt!.Value))
			.OrderBy(g => g.Key)
			.Select(g => new DailyRevenue(g.Key, g.Count(), g.Sum(o => o.TotalPrice)))
			.ToList();

		return new SalesSummary(
			period.From, period.To,
			OrdersPlaced: orders.Count,
			OrdersPaid: paid.Count,
			OrdersCancelled: orders.Count(o => o.Status == OrderStatus.Cancelled),
			OrdersByStatus: orders.GroupBy(o => o.Status.ToString()).ToDictionary(g => g.Key, g => g.Count()),
			GrossRevenue: gross,
			Refunds: refunds,
			NetRevenue: gross - refunds,
			AverageOrderValue: paid.Count == 0 ? 0 : Math.Round(gross / paid.Count, 2),
			CouponDiscounts: paid.Sum(o => o.CouponDiscount),
			LoyaltyDiscounts: paid.Sum(o => o.LoyaltyDiscount),
			ShippingCollected: paid.Sum(o => o.ShippingCost),
			TaxCollected: paid.Sum(o => o.TaxAmount),
			ReturnsRequested: returns.Count,
			ReturnsCompleted: returns.Count(r => r.Status == ReturnStatus.Completed),
			Daily: daily);
	}
}

// ── Best sellers, with return rate ──────────────────────────────────────────
public record ProductSales(Guid ProductId, string ProductName, int UnitsSold, decimal Revenue, int UnitsReturned, double ReturnRate);
public record GetTopProductsQuery(DateTime? From, DateTime? To, int Take = 10) : IQuery<List<ProductSales>>;

public class GetTopProductsHandler(IApplicationDbContext db) : IQueryHandler<GetTopProductsQuery, List<ProductSales>>
{
	public async Task<List<ProductSales>> Handle(GetTopProductsQuery query, CancellationToken ct)
	{
		var period = ReportPeriod.Of(query.From, query.To);

		var lines = await (from item in db.OrderItems.AsNoTracking()
						   join order in db.Orders.AsNoTracking() on item.OrderId equals order.Id
						   where Sold.Statuses.Contains(order.Status) && order.CreatedAt >= period.From && order.CreatedAt <= period.To
						   select new { item.ProductId, item.Quantity, item.Price })
						  .ToListAsync(ct);

		var returned = await (from item in db.ReturnRequests.AsNoTracking().SelectMany(r => r.Items, (r, i) => new { r.Status, r.RequestedAt, i.ProductId, i.Quantity })
							  where item.Status == ReturnStatus.Completed && item.RequestedAt >= period.From
							  select new { item.ProductId, item.Quantity })
							 .ToListAsync(ct);

		var names = (await db.Products.AsNoTracking().Select(p => new { p.Id, p.Name }).ToListAsync(ct))
			.ToDictionary(p => p.Id, p => p.Name);
		var returnedByProduct = returned.GroupBy(r => r.ProductId).ToDictionary(g => g.Key, g => g.Sum(r => r.Quantity));

		return lines
			.GroupBy(l => l.ProductId)
			.Select(g =>
			{
				var units = g.Sum(l => l.Quantity);
				var back = returnedByProduct.GetValueOrDefault(g.Key);
				return new ProductSales(g.Key.Value, names.GetValueOrDefault(g.Key, g.Key.Value.ToString()),
					units, g.Sum(l => l.Price * l.Quantity), back, units == 0 ? 0 : Math.Round((double)back / units, 3));
			})
			.OrderByDescending(p => p.Revenue)
			.Take(Math.Clamp(query.Take, 1, 100))
			.ToList();
	}
}

// ── Coupon codes used ───────────────────────────────────────────────────────
public record CouponUsage(string CouponCode, int Orders, decimal TotalDiscount, decimal Revenue);
public record GetCouponUsageQuery(DateTime? From, DateTime? To) : IQuery<List<CouponUsage>>;

public class GetCouponUsageHandler(IApplicationDbContext db) : IQueryHandler<GetCouponUsageQuery, List<CouponUsage>>
{
	public async Task<List<CouponUsage>> Handle(GetCouponUsageQuery query, CancellationToken ct)
	{
		var period = ReportPeriod.Of(query.From, query.To);
		var orders = await db.Orders.AsNoTracking()
			.Where(o => o.CouponCode != null && Sold.Statuses.Contains(o.Status) &&
						o.CreatedAt >= period.From && o.CreatedAt <= period.To)
			.Select(o => new { o.CouponCode, o.CouponDiscount, o.TotalPrice })
			.ToListAsync(ct);

		return orders.GroupBy(o => o.CouponCode!)
			.Select(g => new CouponUsage(g.Key, g.Count(), g.Sum(o => o.CouponDiscount), g.Sum(o => o.TotalPrice)))
			.OrderByDescending(c => c.Orders)
			.ToList();
	}
}
