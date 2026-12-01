namespace Notification.Api.Models;

public enum NotificationStatus
{
	Sent = 1,
	Failed = 2,
	Skipped = 3   // e.g. no email address on the message
}

/// <summary>
/// One email we sent (or tried to). The Id is the broker MessageId of the event that
/// triggered it, so a redelivered event never sends a second email.
/// </summary>
public class NotificationRecord
{
	public Guid Id { get; set; }
	public string Type { get; set; } = default!;
	public Guid? CustomerId { get; set; }
	public Guid? OrderId { get; set; }
	public string To { get; set; } = string.Empty;
	public string Subject { get; set; } = string.Empty;
	public string Body { get; set; } = string.Empty;
	public NotificationStatus Status { get; set; }
	public int Attempts { get; set; }
	public string? Error { get; set; }
	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
	public DateTime? SentAt { get; set; }
}
