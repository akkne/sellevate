using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Learning.Features.SkillTree.Models;

public sealed class CourseIntroduction : ITenantScoped
{
    public Guid OrganizationId { get; set; }
    public Guid UserId { get; set; }
}
