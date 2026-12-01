namespace Shopping.Web.Models.Ordering;

public enum ReturnStatus
{
    Requested = 1,
    Approved = 2,
    Rejected = 3,
    Completed = 4
}

public record ReturnItemModel(Guid ProductId, int Quantity, decimal UnitRefund);

public record ReturnRequestModel(
    Guid Id,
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
    List<ReturnItemModel> Items);

public record ReturnLineModel(Guid ProductId, int Quantity);
public record RequestReturnRequest(List<ReturnLineModel> Items, string Reason);
public record RequestReturnResponse(Guid ReturnId, decimal RefundAmount);
public record GetReturnsResponse(IEnumerable<ReturnRequestModel> Returns);

/// <summary>Form model for the "request a return" page.</summary>
public class ReturnFormModel
{
    public Guid OrderId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public List<ReturnFormLine> Lines { get; set; } = new();
}

public class ReturnFormLine
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int OrderedQuantity { get; set; }
    public decimal Price { get; set; }
    public int Quantity { get; set; }
}
