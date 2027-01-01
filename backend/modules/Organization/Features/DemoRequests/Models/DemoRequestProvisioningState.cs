namespace Sellevate.Organization.Features.DemoRequests.Models;

/// <summary>
/// Durable progress of a demo request. A retry resumes from the last committed step.
/// </summary>
public enum DemoRequestProvisioningState
{
    /// <summary>Nobody has attempted to provision this lead yet.</summary>
    NotProvisioned,

    /// <summary>
    /// The registry and Identity projection have committed. A retry can recover a previously
    /// issued invite if the original request stopped before recording it on the lead.
    /// </summary>
    OrganizationCreated,

    /// <summary>The organization exists and its first administrator has a working invite.</summary>
    AdminInvited,
}
