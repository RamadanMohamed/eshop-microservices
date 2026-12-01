using Ordering.Domain.Models;

namespace Ordering.Domain.Events;

public record OrderPaidDomainEvent(Order Order) : IDomainEvent;
public record OrderShippedDomainEvent(Order Order) : IDomainEvent;
public record OrderDeliveredDomainEvent(Order Order) : IDomainEvent;
public record OrderCancelledDomainEvent(Order Order, bool WasPaid) : IDomainEvent;
public record ReturnCompletedDomainEvent(ReturnRequest Return) : IDomainEvent;
public record ReturnStatusChangedDomainEvent(ReturnRequest Return) : IDomainEvent;
