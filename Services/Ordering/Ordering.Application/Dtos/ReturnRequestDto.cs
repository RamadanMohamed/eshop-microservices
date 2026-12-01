using Ordering.Domain.Models;

namespace Ordering.Application.Dtos;

public record ReturnItemDto(Guid ProductId, int Quantity, decimal UnitRefund);

public record ReturnRequestDto(Guid Id,
							   Guid OrderId,
							   Guid CustomerId,
							   string Reason,
							   ReturnStatus Status,
							   decimal RefundAmount,
							   string? RefundTransactionId,
							   string? RejectionReason,
							   DateTime RequestedAt,
							   DateTime? ApprovedAt,
							   DateTime? CompletedAt,
							   List<ReturnItemDto> Items);
