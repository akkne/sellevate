using FluentAssertions;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Social.Infrastructure.Identity;

namespace Sellevate.Social.Tests.Unit;

[TestFixture]
public sealed class TeamChatAccessTests
{
    [TestCase(true, false, true, true)]
    [TestCase(false, true, true, true)]
    [TestCase(false, false, true, false)]
    [TestCase(true, false, false, false)]
    public async Task Contact_requires_two_active_members_and_a_leader(
        bool callerLeads, bool colleagueLeads, bool colleagueActive, bool expected)
    {
        var organizationId = Guid.NewGuid();
        var caller = Guid.NewGuid();
        var colleague = Guid.NewGuid();
        var tenant = new TenantContext();
        tenant.SetOrganization(organizationId);
        Guid[] members = colleagueActive ? [caller, colleague] : [caller];
        var leaders = members.Where(person => person == caller ? callerLeads : colleagueLeads);
        var directory = Substitute.For<IIdentityDirectory>();
        directory.GetRosterAsync(default).Returns(new IdentityRoster(members, leaders.ToArray()));
        var access = new TeamChatAccess(directory, tenant);

        (await access.CanContactAsync(caller, colleague, default)).Should().Be(expected);
        (await access.CanContactAsync(caller, caller, default)).Should().BeFalse();
        await directory.Received(1).GetRosterAsync(default);
    }

    [Test]
    public async Task Missing_tenant_must_not_consult_the_directory()
    {
        var directory = Substitute.For<IIdentityDirectory>();
        var access = new TeamChatAccess(directory, new TenantContext());
        (await access.CanContactAsync(Guid.NewGuid(), Guid.NewGuid(), default)).Should().BeFalse();
        await directory.DidNotReceiveWithAnyArgs().GetRosterAsync(default);
    }
}
