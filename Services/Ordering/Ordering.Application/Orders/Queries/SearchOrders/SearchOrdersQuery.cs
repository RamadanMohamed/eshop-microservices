using BuildingBlocks.CQRS;
using BuildingBlocks.Pagination;
using Microsoft.EntityFrameworkCore;
using Ordering.Application.Data;
using Ordering.Application.Dtos;
using Ordering.Application.Extentions;
using Ordering.Domain.Enums;

namespace Ordering.Application.Orders.Queries.SearchOrders;

public record SearchOrdersQuery(OrderStatus? Status, string? Search, int PageIndex = 0, int PageSize = 20)
	: IQuery<SearchOrdersResult>;
public record SearchOrdersResult(PaginatedResult<OrderDto> Orders);

public class SearchOrdersHandler(IApplicationDbContext db) : IQueryHandler<SearchOrdersQuery, SearchOrdersResult>
{
	public async Task<SearchOrdersResult> Handle(SearchOrdersQuery query, CancellationToken ct)
	{
		var orders = db.Orders.AsNoTracking();
		if (query.Status is not null)
			orders = orders.Where(o => o.Status == query.Status);
		if (!string.IsNullOrWhiteSpace(query.Search))
		{
			var term = query.Search.Trim();
			orders = orders.Where(o => o.OrderName.Value.Contains(term) ||
									   o.ShippingAddress.EmailAddress!.Contains(term) ||
									   o.ShippingAddress.LastName.Contains(term));
		}

		var pageSize = Math.Clamp(query.PageSize, 1, 100);
		var pageIndex = Math.Max(0, query.PageIndex);
		var count = await orders.LongCountAsync(ct);
		var page = await orders.Include(o => o.OrderItems)
			.OrderByDescending(o => o.CreatedAt)
			.Skip(pageIndex * pageSize)
			.Take(pageSize)
			.ToListAsync(ct);

		return new SearchOrdersResult(new PaginatedResult<OrderDto>(pageIndex, pageSize, count, page.ToOrderDtoList()));
	}
}
