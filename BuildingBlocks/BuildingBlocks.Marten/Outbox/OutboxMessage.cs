using BuildingBlocks.Messaging.Events;
using System.Text.Json;

namespace BuildingBlocks.Marten.Outbox;

/// <summary>
/// An integration event saved in the same Marten transaction as the business change.
/// <see cref="OutboxProcessor"/> publishes it to the broker afterwards.
/// </summary>
public class OutboxMessage
{
	public Guid Id { get; set; }
	public string Type { get; set; } = default!;
	public string Content { get; set; } = default!;
	public DateTime OccurredOn { get; set; }
	public DateTime? ProcessedOn { get; set; }
	public int Attempts { get; set; }
	public string? Error { get; set; }

	public static OutboxMessage From(IntegrationEvent integrationEvent)
	{
		var eventType = integrationEvent.GetType();
		return new OutboxMessage
		{
			// Same Id as the event, so it becomes the broker MessageId consumers deduplicate on
			Id = integrationEvent.Id,
			Type = eventType.AssemblyQualifiedName!,
			Content = JsonSerializer.Serialize(integrationEvent, eventType),
			OccurredOn = integrationEvent.OccuredOn
		};
	}
}
