using System.Text.Json.Serialization;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using Sellevate.Ai.Features.Dialog.Buyer;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai.Features.Dialog.Models;

public sealed class DialogSession : ITenantScoped
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = null!;

    /// <summary>
    /// Phase 40.11. Owning organization; never empty. Mongo has no row-level security, so unlike
    /// every Postgres table in this codebase there is no database-side net under this field: the
    /// filter is application-level and lives in exactly one place,
    /// <c>DialogSessionRepository</c> (docs/operations/tenancy.md 1.6, docs/AI_DIALOG.md).
    ///
    /// <para>
    /// The existing MongoDB compound indexes start with the organization key.
    /// </para>
    /// </summary>
    [BsonElement("organizationId")]
    [BsonRepresentation(BsonType.String)]
    public Guid OrganizationId { get; set; }

    [BsonElement("userId")]
    [BsonRepresentation(BsonType.String)]
    public Guid UserId { get; set; }

    [BsonElement("bundleId")]
    [BsonRepresentation(BsonType.String)]
    public Guid BundleId { get; set; }

    [BsonElement("modeId")]
    [BsonRepresentation(BsonType.String)]
    public Guid ModeId { get; set; }

    [BsonElement("status")]
    public DialogSessionStatus Status { get; set; } = DialogSessionStatus.Active;

    [BsonElement("messages")]
    public List<DialogMessage> Messages { get; set; } = [];

    [BsonElement("feedback")]
    public DialogFeedback? Feedback { get; set; }

    [BsonElement("xpEarned")]
    public int XpEarned { get; set; }

    [BsonElement("companyCallContext")]
    public CompanyCallContext? CompanyCallContext { get; set; }

    [BsonElement("customScenarioContext")]
    public CustomScenarioContext? CustomScenarioContext { get; set; }

    /// <summary>
    /// AI snapshots Learning's assignment brief when practice starts. Closing or
    /// editing the assignment later cannot change the active persona.
    /// </summary>
    [BsonElement("assignmentPracticeContext")]
    public AssignmentPracticeContext? AssignmentPracticeContext { get; set; }

    [BsonElement("partnerVoice")]
    [BsonIgnoreIfNull]
    public string? PartnerVoice { get; set; }

    [BsonElement("voiceSeconds")]
    public int VoiceSeconds { get; set; }

    [BsonElement("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [BsonElement("completedAt")]
    public DateTime? CompletedAt { get; set; }

    [BsonElement("buyerProfile")]
    [BsonIgnoreIfNull]
    [JsonIgnore]
    internal BuyerProfile? BuyerProfile { get; set; }
}
