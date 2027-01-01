using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sellevate.BuildingBlocks.Eventing;

/// <summary>Versioned JSON payload shared by publishing modules and local event handlers.</summary>
public sealed record EventEnvelope
{
    /// <summary>Unique id of this event instance. Useful for correlating nested handlers and diagnostics.</summary>
    public required Guid EventId { get; init; }

    /// <summary>When the event occurred, in UTC.</summary>
    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>Logical event type, e.g. <c>user.registered</c> (matches the topic name by convention).</summary>
    public required string Type { get; init; }

    /// <summary>Schema version of <see cref="Data"/>; lets payloads evolve without breaking old consumers.</summary>
    public required int Version { get; init; }

    /// <summary>
    /// The organization (tenant) this event belongs to, or <c>null</c> for a platform-global
    /// event. Only handlers explicitly registered for global events may accept a missing organization.
    /// </summary>
    public Guid? OrganizationId { get; init; }

    /// <summary>The event payload, carried opaquely as JSON.</summary>
    public required JsonElement Data { get; init; }

    /// <summary>Shared JSON options — camelCase, used for both envelope and payload (de)serialization.</summary>
    [JsonIgnore]
    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web);

    /// <summary>Build an envelope around <paramref name="data"/>, stamping a fresh id and the current UTC time.</summary>
    public static EventEnvelope Create<TData>(string type, TData data, int version = 1, Guid? organizationId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        return new EventEnvelope
        {
            EventId = Guid.NewGuid(),
            OccurredAt = DateTimeOffset.UtcNow,
            Type = type,
            Version = version,
            OrganizationId = organizationId,
            Data = JsonSerializer.SerializeToElement(data, JsonOptions),
        };
    }

    /// <summary>Deserialize <see cref="Data"/> into the concrete payload contract <typeparamref name="TData"/>.</summary>
    public TData? DataAs<TData>() => Data.Deserialize<TData>(JsonOptions);
}
