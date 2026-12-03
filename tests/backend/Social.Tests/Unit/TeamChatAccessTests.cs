using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Identity;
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
        using var client = new HttpClient(new RosterHandler(organizationId, members, leaders))
        {
            BaseAddress = new Uri("http://identity/")
        };
        var access = new TeamChatAccess(client, tenant);

        (await access.CanContactAsync(caller, colleague, default)).Should().Be(expected);
        (await access.CanContactAsync(caller, caller, default)).Should().BeFalse();
    }

    private sealed class RosterHandler(Guid organizationId, Guid[] members, IEnumerable<Guid> leaders) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.RequestUri!.AbsolutePath.Should().Be("/internal/memberships/active");
            request.Headers.GetValues(IdentityHeaders.OrganizationId).Single().Should().Be(organizationId.ToString());
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { userIds = members, administratorUserIds = leaders })
            });
        }
    }
}
