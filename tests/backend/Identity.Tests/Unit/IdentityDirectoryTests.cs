using FluentAssertions;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Identity.Features.Membership;
using Sellevate.Identity.Features.Membership.Models;
using Sellevate.Identity.Infrastructure.Data;
using Sellevate.Identity.Tests.Helpers;

namespace Sellevate.Identity.Tests.Unit;

[TestFixture]
public sealed class IdentityDirectoryTests
{
    private static readonly Guid CallingOrganizationId = Guid.Parse("aaaaaaaa-0000-4000-8000-000000000001");
    private static readonly Guid OtherOrganizationId = Guid.Parse("bbbbbbbb-0000-4000-8000-000000000002");

    private IdentityDbContext _databaseContext = null!;
    private TenantContext _tenantContext = null!;
    private IIdentityDirectory _directory = null!;

    [SetUp]
    public void SetUp()
    {
        _tenantContext = new TenantContext();
        _tenantContext.SetOrganization(CallingOrganizationId);
        _databaseContext = InMemoryDbContextFactory.Create(
            databaseName: $"internal-memberships-{Guid.NewGuid()}", _tenantContext);
        _directory = new IdentityDirectory(new InMemoryIdentityQueries(_databaseContext), _tenantContext);
    }

    [TearDown]
    public void TearDown() => _databaseContext.Dispose();

    private async Task SeedAsync(params Membership[] memberships)
    {
        _databaseContext.Memberships.AddRange(memberships);
        await _databaseContext.SaveChangesAsync();
    }

    private static Membership Member(
        Guid userId,
        OrgRole role = OrgRole.Manager,
        MembershipStatus status = MembershipStatus.Active,
        Guid? organizationId = null) =>
        new()
        {
            UserId = userId,
            OrganizationId = organizationId ?? CallingOrganizationId,
            Role = role,
            Status = status,
            JoinedAt = DateTime.UnixEpoch,
            DeactivatedAt = status == MembershipStatus.Deactivated ? DateTime.UnixEpoch : null,
        };

    private static Guid User(int index) =>
        Guid.Parse($"cccccccc-0000-4000-8000-{index:D12}");

    /// <summary>
    /// The administrator list is a subset of the user list, and it holds only the two tenancy
    /// administrator roles. A Manager reaching it would send "the team has not started" to the team.
    /// </summary>
    [Test]
    public async Task Administrators_are_a_subset_of_the_roster_and_hold_only_the_two_tenancy_roles()
    {
        await SeedAsync(
            Member(User(1)),
            Member(User(2)),
            Member(User(3), OrgRole.TenancyAdmin),
            Member(User(4), OrgRole.TenancySuperAdmin));

        var payload = await _directory.GetRosterAsync();

        payload.MemberIds.Should().BeEquivalentTo([User(1), User(2), User(3), User(4)]);
        payload.AdministratorIds.Should().BeEquivalentTo([User(3), User(4)]);
        payload.AdministratorIds.Should().BeSubsetOf(payload.MemberIds);
    }

    [Test]
    public async Task A_manager_is_never_an_administrator()
    {
        await SeedAsync(Member(User(1)), Member(User(2)));

        var payload = await _directory.GetRosterAsync();

        payload.MemberIds.Should().HaveCount(2);
        payload.AdministratorIds.Should().BeEmpty();
    }

    /// <summary>
    /// Leaving an organization is a status change, not a row deletion (Phase 40.7), so this filter is
    /// the only thing standing between an ex-employee and every assignment issued after their last day.
    /// </summary>
    [Test]
    public async Task A_deactivated_member_is_in_neither_list()
    {
        await SeedAsync(
            Member(User(1)),
            Member(User(2), status: MembershipStatus.Deactivated));

        var payload = await _directory.GetRosterAsync();

        payload.MemberIds.Should().Equal(User(1));
        payload.AdministratorIds.Should().BeEmpty();
    }

    /// <summary>
    /// A deactivated administrator is the more expensive half of the same rule: an email to a former
    /// manager listing the names of their former subordinates is about data, not convenience.
    /// </summary>
    [Test]
    public async Task A_deactivated_administrator_is_in_neither_list()
    {
        await SeedAsync(
            Member(User(1), OrgRole.TenancyAdmin),
            Member(User(2), OrgRole.TenancySuperAdmin, MembershipStatus.Deactivated));

        var payload = await _directory.GetRosterAsync();

        payload.MemberIds.Should().Equal(User(1));
        payload.AdministratorIds.Should().Equal(User(1));
    }

    /// <summary>
    /// The organization is read from <see cref="ITenantContext"/> and from nothing in the request, so
    /// another organization's roster is not reachable through this directory.
    /// </summary>
    [Test]
    public async Task Another_organizations_members_are_never_returned()
    {
        await SeedAsync(
            Member(User(1)),
            Member(User(2), OrgRole.TenancyAdmin, organizationId: OtherOrganizationId),
            Member(User(3), organizationId: OtherOrganizationId));

        var payload = await _directory.GetRosterAsync();

        payload.MemberIds.Should().Equal(User(1));
        payload.AdministratorIds.Should().BeEmpty();
    }

    [Test]
    public async Task An_organization_with_no_active_members_returns_two_empty_lists_rather_than_failing()
    {
        await SeedAsync(Member(User(1), status: MembershipStatus.Deactivated));

        var payload = await _directory.GetRosterAsync();

        payload.MemberIds.Should().BeEmpty();
        payload.AdministratorIds.Should().BeEmpty();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Directory_reads_without_a_selected_organization_are_refused(bool systemMode)
    {
        await SeedAsync(Member(User(1)), Member(User(2), OrgRole.TenancyAdmin));
        var context = new TenantContext();
        if (systemMode)
        {
            context.EnterSystemMode();
        }

        IIdentityDirectory directory = new IdentityDirectory(new InMemoryIdentityQueries(_databaseContext), context);
        var roster = () => directory.GetRosterAsync();
        var friends = () => directory.FindFriendsAsync(User(1), "Sam", null);

        await roster.Should().ThrowAsync<InvalidOperationException>();
        await friends.Should().ThrowAsync<InvalidOperationException>();
    }

    [Test]
    public void The_payload_publishes_ids_only_and_never_a_role_directory()
    {
        typeof(IdentityRoster).GetProperties().Select(property => property.Name)
            .Should().BeEquivalentTo([nameof(IdentityRoster.MemberIds), nameof(IdentityRoster.AdministratorIds)]);
    }
}
