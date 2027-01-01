namespace Sellevate.Notification.Common.Constants;

/// <summary>
/// JWT claim types this service reads off an incoming principal.
/// </summary>
public static class ClaimTypeNames
{
    /// <summary>
    /// Raw JWT subject for authenticated principals with inbound claim mapping disabled.
    /// </summary>
    public const string Subject = "sub";
}
