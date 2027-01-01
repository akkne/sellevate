namespace Sellevate.Identity.Features.PlatformAdmin.Exceptions;

public enum PlatformAdminRejectionReason
{
    /// <summary>The organization identifier does not exist in the local registry projection.</summary>
    OrganizationNotKnown = 0,

    /// <summary>The organization is suspended — it may neither be entered nor staffed.</summary>
    OrganizationSuspended = 1,

    /// <summary>The caller is already inside an impersonation session. Impersonating from an
    /// impersonation token would let one borrowed identity reach another.</summary>
    ImpersonationChainingForbidden = 2,
    UserNotKnown = 3
}
