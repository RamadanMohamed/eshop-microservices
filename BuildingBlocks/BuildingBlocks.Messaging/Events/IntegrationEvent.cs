
namespace BuildingBlocks.Messaging.Events;

public record IntegrationEvent
{
    // Stable values (set once at creation) so the event can be stored in an outbox
    // and deduplicated by the consumer's inbox using the same Id.
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTime OccuredOn { get; init; } = DateTime.UtcNow;
    public string EventType => GetType().AssemblyQualifiedName!;
}
