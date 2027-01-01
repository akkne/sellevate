using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai.Features.Quotas.Models;

/// <summary>
/// The <c>ai</c> schema holds one row of voice and model allowances per organization.
/// The meter reads the same row the administrator edits. A missing row or null limit
/// selects the corresponding <c>AiQuotas</c> default.
/// </summary>
public sealed class OrganizationQuota : ITenantScoped
{
    public Guid OrganizationId { get; set; }

    /// <summary>Voice minutes per UTC day for the whole organization. Null = platform default, 0 = window disabled.</summary>
    public int? VoiceDailyLimitMinutes { get; set; }

    /// <summary>Voice minutes per UTC month for the whole organization. Null = platform default, 0 = window disabled.</summary>
    public int? VoiceMonthlyLimitMinutes { get; set; }

    /// <summary>Prompt + completion tokens per UTC month across every model. Null = platform default, 0 = no limit.</summary>
    public long? LlmMonthlyTokenLimit { get; set; }

    /// <summary>
    /// Percent of the monthly LLM allowance batch work may not touch, so a background pipeline stops
    /// before the learners do. Null = platform default.
    /// </summary>
    public int? BatchReservePercent { get; set; }

    /// <summary>Free text for the operator: which contract this number came from, who asked for the raise.</summary>
    public string? Note { get; set; }

    public DateTime UpdatedAt { get; set; }
}
