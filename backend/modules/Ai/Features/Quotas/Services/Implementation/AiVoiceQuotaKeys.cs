namespace Sellevate.Ai.Features.Quotas.Services.Implementation;

/// <summary>
/// The meter and spend report use the same organization-wide voice counters in Redis.
/// The <c>voice:org:</c> segment keeps them distinct from per-user counters, whose
/// corresponding segment contains a GUID.
/// </summary>
internal static class AiVoiceQuotaKeys
{
    public static string Day(Guid organizationId, DateTime now) =>
        $"org:{organizationId}:voice:org:day:{now.Year}:{now.Month}:{now.Day}";

    public static string Month(Guid organizationId, DateTime now) =>
        $"org:{organizationId}:voice:org:month:{now.Year}:{now.Month}";

    public static long DayExpiryUnix(DateTime now) =>
        (long)(new DateTime(now.Year, now.Month, now.Day, 0, 0, 0, DateTimeKind.Utc).AddDays(1) - DateTime.UnixEpoch)
        .TotalSeconds;

    public static long MonthExpiryUnix(DateTime now) =>
        (long)(new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1) - DateTime.UnixEpoch)
        .TotalSeconds;
}
