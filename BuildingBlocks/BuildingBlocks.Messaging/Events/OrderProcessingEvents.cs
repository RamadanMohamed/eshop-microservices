namespace BuildingBlocks.Messaging.Events;

// ─────────────────────────────────────────────────────────────────────────────
// Messages exchanged while an order is processed.
// The order saga (Ordering service) publishes the *Command messages and reacts
// to the *Event messages. Every message carries the OrderId it belongs to, which
// is also the saga's correlation id.
// ─────────────────────────────────────────────────────────────────────────────

public record OrderLineItem
{
    public Guid ProductId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public int Quantity { get; init; }
    public decimal UnitPrice { get; init; }
}

/// <summary>An order was created and is ready to be processed. Starts the order saga.</summary>
public record OrderSubmittedEvent : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public Guid CustomerId { get; init; }
    public decimal TotalAmount { get; init; }
    public string? CouponCode { get; init; }
    public int LoyaltyPointsToRedeem { get; init; }
    public List<OrderLineItem> Items { get; init; } = new();
}

// ── Inventory ───────────────────────────────────────────────────────────────

public record ReserveInventoryCommand : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public List<OrderLineItem> Items { get; init; } = new();
}

public record InventoryReservedEvent : IntegrationEvent
{
    public Guid OrderId { get; init; }
}

public record InventoryReservationFailedEvent : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public string Reason { get; init; } = string.Empty;
}

/// <summary>Compensation: give reserved stock back (order failed or was cancelled).</summary>
public record ReleaseInventoryCommand : IntegrationEvent
{
    public Guid OrderId { get; init; }
}

/// <summary>The order shipped: reserved stock leaves the warehouse for good.</summary>
public record CommitInventoryCommand : IntegrationEvent
{
    public Guid OrderId { get; init; }
}

// ── Loyalty ─────────────────────────────────────────────────────────────────

public record RedeemLoyaltyPointsCommand : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public Guid CustomerId { get; init; }
    public int Points { get; init; }
}

public record LoyaltyPointsRedeemedEvent : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public int Points { get; init; }
}

public record LoyaltyPointsRedemptionFailedEvent : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public string Reason { get; init; } = string.Empty;
}

/// <summary>Compensation: return redeemed points to the customer.</summary>
public record RefundLoyaltyPointsCommand : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public Guid CustomerId { get; init; }
    public int Points { get; init; }
}

// ── Payment ─────────────────────────────────────────────────────────────────

public record ProcessPaymentCommand : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public Guid CustomerId { get; init; }
    public decimal Amount { get; init; }
}

public record PaymentSucceededEvent : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public string TransactionId { get; init; } = string.Empty;
}

public record PaymentFailedEvent : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public string Reason { get; init; } = string.Empty;
}

/// <summary>Compensation: refund a payment (order cancelled after it was paid).</summary>
public record RefundPaymentCommand : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public string TransactionId { get; init; } = string.Empty;
    public decimal Amount { get; init; }
}

// ── Order lifecycle (published by Ordering for other services) ──────────────

public record OrderPaidEvent : IntegrationEvent
{
    public List<OrderLineItem> Items { get; init; } = new();
    // Who to notify (taken from the order's shipping address)
    public string CustomerEmail { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public Guid OrderId { get; init; }
    public Guid CustomerId { get; init; }
    public decimal Amount { get; init; }
    public string? CouponCode { get; init; }
    public decimal CouponDiscount { get; init; }
    public decimal ShippingCost { get; init; }
    public decimal TaxAmount { get; init; }
    public decimal LoyaltyDiscount { get; init; }
}

/// <summary>A customer or admin asked to cancel an order that is awaiting shipment.</summary>
public record OrderCancellationRequestedEvent : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public string Reason { get; init; } = string.Empty;
}

public record OrderShippedEvent : IntegrationEvent
{
    // Who to notify (taken from the order's shipping address)
    public string CustomerEmail { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public Guid OrderId { get; init; }
    public Guid CustomerId { get; init; }
    public string Carrier { get; init; } = string.Empty;
    public string TrackingNumber { get; init; } = string.Empty;
}

public record OrderDeliveredEvent : IntegrationEvent
{
    public List<OrderLineItem> Items { get; init; } = new();
    // Who to notify (taken from the order's shipping address)
    public string CustomerEmail { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public Guid OrderId { get; init; }
    public Guid CustomerId { get; init; }
    public decimal Amount { get; init; }
}

public record OrderCancelledEvent : IntegrationEvent
{
    // Who to notify (taken from the order's shipping address)
    public string CustomerEmail { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public Guid OrderId { get; init; }
    public Guid CustomerId { get; init; }
    public string Reason { get; init; } = string.Empty;
    public string? CouponCode { get; init; }
    public bool WasPaid { get; init; }
}

// ── Catalog ─────────────────────────────────────────────────────────────────

/// <summary>A product was added to the catalog (Inventory opens a stock record for it).</summary>
public record ProductCreatedEvent : IntegrationEvent
{
    public Guid ProductId { get; init; }
    public string Name { get; init; } = string.Empty;
    public decimal Price { get; init; }

    /// <summary>Units already in stock (e.g. from an imported supplier feed); 0 for products created by hand.</summary>
    public int InitialStock { get; init; }
}

public record ProductUpdatedEvent : IntegrationEvent
{
    public Guid ProductId { get; init; }
    public string Name { get; init; } = string.Empty;
    public decimal CurrentPrice { get; init; }
}

public record ProductDeletedEvent : IntegrationEvent
{
    public Guid ProductId { get; init; }
}

/// <summary>Reviews changed for a product (Catalog shows the new average).</summary>
public record ProductRatingChangedEvent : IntegrationEvent
{
    public Guid ProductId { get; init; }
    public double AverageRating { get; init; }
    public int ReviewCount { get; init; }
}

// ── Shipping ────────────────────────────────────────────────────────────────

/// <summary>The carrier reported the parcel delivered (Ordering completes the order).</summary>
public record ShipmentDeliveredEvent : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public DateTime DeliveredAt { get; init; }
}

// ── Customers ───────────────────────────────────────────────────────────────

public record CustomerRegisteredEvent : IntegrationEvent
{
    public Guid CustomerId { get; init; }
    public string UserName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
}

// ── Returns ─────────────────────────────────────────────────────────────────

/// <summary>A return was requested, approved or rejected (for customer emails).</summary>
public record ReturnStatusChangedEvent : IntegrationEvent
{
    public Guid ReturnId { get; init; }
    public Guid OrderId { get; init; }
    public Guid CustomerId { get; init; }
    public string CustomerEmail { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string? Note { get; init; }
    public decimal RefundAmount { get; init; }
}

/// <summary>Returned goods were received and the customer was refunded.</summary>
public record ReturnCompletedEvent : IntegrationEvent
{
    // Who to notify (taken from the order's shipping address)
    public string CustomerEmail { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public Guid ReturnId { get; init; }
    public Guid OrderId { get; init; }
    public Guid CustomerId { get; init; }
    public decimal RefundAmount { get; init; }
    public List<OrderLineItem> Items { get; init; } = new();
}
