using BuildingBlocks.CQRS;
using BuildingBlocks.Pagination;
using Microsoft.EntityFrameworkCore;
using Ordering.Application.Data;
using Ordering.Application.Dtos;
using Ordering.Application.Extentions;
using Ordering.Domain.Models;
using Ordering.Domain.ValueObjects;

namespace Ordering.Application.Returns;

public record GetReturnByIdQuery(Guid ReturnId) : IQuery<GetReturnByIdResult>;
public record GetReturnByIdResult(ReturnRequestDto Return);

public class GetReturnByIdHandler(IApplicationDbContext db) : IQueryHandler<GetReturnByIdQuery, GetReturnByIdResult>
{
	public async Task<GetReturnByIdResult> Handle(GetReturnByIdQuery query, CancellationToken ct)
	{
		var request = await db.ReturnRequests.Include(r => r.Items).AsNoTracking()
			.FirstOrDefaultAsync(r => r.Id == query.ReturnId, ct)
			?? throw new BuildingBlocks.Exceptions.NotFoundException("ReturnRequest", query.ReturnId);
		return new GetReturnByIdResult(request.ToDto());
	}
}

public record GetReturnsByOrderQuery(Guid OrderId) : IQuery<GetReturnsResult>;
public record GetReturnsByCustomerQuery(Guid CustomerId) : IQuery<GetReturnsResult>;
public record GetReturnsResult(IEnumerable<ReturnRequestDto> Returns);

public class GetReturnsByOrderHandler(IApplicationDbContext db) : IQueryHandler<GetReturnsByOrderQuery, GetReturnsResult>
{
	public async Task<GetReturnsResult> Handle(GetReturnsByOrderQuery query, CancellationToken ct)
	{
		var orderId = OrderId.Of(query.OrderId);
		var returns = await db.ReturnRequests.Include(r => r.Items).AsNoTracking()
			.Where(r => r.OrderId == orderId)
			.OrderByDescending(r => r.RequestedAt)
			.ToListAsync(ct);
		return new GetReturnsResult(returns.Select(r => r.ToDto()));
	}
}

public class GetReturnsByCustomerHandler(IApplicationDbContext db) : IQueryHandler<GetReturnsByCustomerQuery, GetReturnsResult>
{
	public async Task<GetReturnsResult> Handle(GetReturnsByCustomerQuery query, CancellationToken ct)
	{
		var customerId = CoustomerId.Of(query.CustomerId);
		var returns = await db.ReturnRequests.Include(r => r.Items).AsNoTracking()
			.Where(r => r.CustomerId == customerId)
			.OrderByDescending(r => r.RequestedAt)
			.ToListAsync(ct);
		return new GetReturnsResult(returns.Select(r => r.ToDto()));
	}
}

/// <summary>All returns for staff, newest first, optionally filtered by status.</summary>
public record GetReturnsQuery(PaginationRequest Pagination, ReturnStatus? Status) : IQuery<GetPagedReturnsResult>;
public record GetPagedReturnsResult(PaginatedResult<ReturnRequestDto> Returns);

public class GetReturnsHandler(IApplicationDbContext db) : IQueryHandler<GetReturnsQuery, GetPagedReturnsResult>
{
	public async Task<GetPagedReturnsResult> Handle(GetReturnsQuery query, CancellationToken ct)
	{
		var source = db.ReturnRequests.AsNoTracking();
		if (query.Status is not null)
			source = source.Where(r => r.Status == query.Status);

		var count = await source.LongCountAsync(ct);
		var page = await source.Include(r => r.Items)
			.OrderByDescending(r => r.RequestedAt)
			.Skip(query.Pagination.PageIndex * query.Pagination.PageSize)
			.Take(query.Pagination.PageSize)
			.ToListAsync(ct);

		return new GetPagedReturnsResult(new PaginatedResult<ReturnRequestDto>(
			query.Pagination.PageIndex, query.Pagination.PageSize, count, page.Select(r => r.ToDto())));
	}
}
