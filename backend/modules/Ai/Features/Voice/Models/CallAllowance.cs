using Sellevate.BuildingBlocks.Contracts.Ai;

namespace Sellevate.Ai.Features.Voice.Models;

/// <summary>Account-wide connected time in milliseconds, independent of company and dialog history.</summary>
public sealed record CallAllowance(string Id, long Revision = 0, long Spent = 0,
    string? Session = null, string? Connection = null, long Since = 0, long Until = 0)
{
    public const int LimitSeconds = 300;
    public const int LeaseMilliseconds = 20_000;

    public long Remaining(long now) =>
        Math.Max(0, LimitSeconds * 1000L - Spent - Math.Clamp(now - Since, 0, Until - Since));

    public bool IsLive(long now) => Connection is not null && now < Until;

    public ExerciseCallAllowance ForExercise(Guid exerciseId, Guid connection, long now)
        => new(Remaining(now), IsLive(now) && Connection == connection.ToString() && Session == exerciseId.ToString());

    public CallAllowance Settle(long now) =>
        new(Id, Revision + 1, LimitSeconds * 1000L - Remaining(now));
}
