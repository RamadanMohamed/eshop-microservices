using BuildingBlocks.CQRS;
using Microsoft.EntityFrameworkCore;
using Ordering.Application.Data;
using Ordering.Application.Dtos;
using Ordering.Application.Exceptions;
using Ordering.Application.Extentions;
using Ordering.Domain.ValueObjects;

namespace Ordering.Application.Orders.Queries.GetOrderById;

public record GetOrderByIdQuery(Guid OrderId) : IQuery<GetOrderByIdResult>;
public record GetOrderByIdResult(OrderDto Order);

public class GetOrderByIdHandler(IApplicationDbContext db) : IQueryHandler<GetOrderByIdQuery, GetOrderByIdResult>
{
	public async Task<GetOrderByIdResult> Handle(GetOrderByIdQuery query, CancellationToken ct)
	{
		var orderId = OrderId.Of(query.OrderId);
		var order = await db.Orders
			.Include(o => o.OrderItems)
			.AsNoTracking()
			.FirstOrDefaultAsync(o => o.Id == orderId, ct)
			?? throw new OrderNotFoundException(query.OrderId);

		return new GetOrderByIdResult(order.ToOrderDto());
	}
}
