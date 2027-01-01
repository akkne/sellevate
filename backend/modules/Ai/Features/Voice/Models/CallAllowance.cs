using MongoDB.Bson.Serialization.Attributes;
using Sellevate.BuildingBlocks.Contracts.Ai;

namespace Sellevate.Ai.Features.Voice.Models;

/// <summary>Account-wide connected time in milliseconds, independent of company and dialog history.</summary>
public sealed record CallAllowance(string Id, long Revision = 0, long Spent = 0,
    string? Session = null, string? Connection = null, long Since = 0, long Until = 0)
{
    public const int LimitSeconds = 300;
    public const int LeaseMilliseconds = 20_000;

    /// <summary>Resolved from server settings on every read so removing the exemption restores the limit.</summary>
    [BsonIgnore]
    public bool Unlimited { get; init; }

    private long Used(long now) => Spent + Math.Clamp(now - Since, 0, Until - Since);

    /// <summary>Unlimited calls still renew their short lease and need a positive, timer-safe horizon.</summary>
    public long Remaining(long now) =>
        Unlimited ? int.MaxValue : Math.Max(0, LimitSeconds * 1000L - Used(now));

    public bool IsLive(long now) => Connection is not null && now < Until;

    public ExerciseCallAllowance ForExercise(Guid exerciseId, Guid connection, long now)
        => new(Remaining(now), IsLive(now) && Connection == connection.ToString() && Session == exerciseId.ToString());

    public CallAllowance Settle(long now) =>
        new(Id, Revision + 1, Used(now)) { Unlimited = Unlimited };
}
