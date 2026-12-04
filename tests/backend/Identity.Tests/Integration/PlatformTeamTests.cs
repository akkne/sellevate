using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Sellevate.Identity.Features.Auth.Models;
using Sellevate.Identity.Features.Membership.Models;
using Sellevate.Identity.Features.Organizations.Models;
using Sellevate.Identity.Features.PlatformAdmin.Models;
using Sellevate.Identity.Infrastructure.Data;
using Sellevate.Identity.Tests.Helpers;

namespace Sellevate.Identity.Tests.Integration;

[TestFixture]
[Category("Integration")]
public class PlatformTeamTests
{
    private TestWebApplicationFactory Factory => IntegrationTestSetup.Factory;

    [Test]
    public async Task Assign_transfer_and_remove_preserve_one_active_team_and_personal_access()
    {
        var user = await TestUserSeeder.SeedUserAsync(Factory, $"teams-{Guid.NewGuid():N}@test.com");
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await TestOrganizationSeeder.SeedOrganizationAsync(Factory, first);
        await TestOrganizationSeeder.SeedOrganizationAsync(Factory, second);
        using var owner = IntegrationTestSetup.CreateTeamStaffingClient(first);
        var path = $"/admin/platform/users/{user.Id}/team";
        var personal = Factory.CreateAuthenticatedClient(user.Id, user.Email, user.DisplayName, organizationId: user.Id);
        (await personal.GetAsync("/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
        foreach (var (team, role) in new[] { (first, "Manager"), (first, "TenancyAdmin"), (second, "Manager"), (second, "Manager") })
        {
            (await owner.PutAsJsonAsync(path, new { organizationId = team, role })).StatusCode.Should().Be(HttpStatusCode.NoContent);
            var active = await owner.GetFromJsonAsync<List<PlatformTeamMemberDto>>("/admin/platform/team-memberships");
            active!.Where(member => member.UserId == user.Id).Should().ContainSingle()
                .Which.Should().Be(new PlatformTeamMemberDto(user.Id, team, role));
        }
        (await personal.GetAsync("/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        foreach (var _ in Enumerable.Range(0, 2))
        {
            (await owner.DeleteAsync(path)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        }
        (await personal.GetAsync("/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
        using var scope = Factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var history = await database.Memberships.Where(member => member.UserId == user.Id).ToListAsync();
        history.Should().HaveCount(2).And.OnlyContain(member => member.Status == MembershipStatus.Deactivated);
    }

    [TestCase(UserRole.User, "Manager")]
    [TestCase(UserRole.User, "TenancySuperAdmin")]
    [TestCase(UserRole.Admin, "TenancyAdmin")]
    public async Task Team_staffing_requires_a_platform_superadministrator(UserRole platformRole, string orgRole)
    {
        var team = Guid.NewGuid();
        using var client = Factory.CreateAuthenticatedClient(Guid.NewGuid(), "tester@test.com", "Tester", platformRole, team, orgRole);
        var path = $"/admin/platform/users/{Guid.NewGuid()}/team";
        (await client.GetAsync("/admin/platform/team-memberships")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PutAsJsonAsync(path, new { organizationId = team, role = "Manager" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.DeleteAsync(path)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Invalid_target_or_role_preserves_existing_team()
    {
        var current = Guid.NewGuid();
        var suspended = Guid.NewGuid();
        await TestOrganizationSeeder.SeedOrganizationAsync(Factory, suspended, status: OrganizationReplicaStatus.Suspended);
        var user = await TestUserSeeder.SeedUserAsync(Factory, $"teams-{Guid.NewGuid():N}@test.com", organizationId: current);
        using var owner = IntegrationTestSetup.CreateTeamStaffingClient(current);
        var path = $"/admin/platform/users/{user.Id}/team";
        (await owner.PutAsJsonAsync(path, new { organizationId = suspended, role = "Manager" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await owner.PutAsJsonAsync(path, new { organizationId = current, role = "SuperAdmin" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await owner.PutAsJsonAsync(path, new { organizationId = Guid.NewGuid(), role = "Manager" })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var active = await owner.GetFromJsonAsync<List<PlatformTeamMemberDto>>("/admin/platform/team-memberships");
        active!.Should().Contain(new PlatformTeamMemberDto(user.Id, current, "Manager"));
    }
}
