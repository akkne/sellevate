using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Social.Infrastructure.Identity;

namespace Sellevate.Social.Tests.Unit;

[TestFixture]
public sealed class PersonalFriendScopeTests
{
    [Test]
    public void Two_personal_accounts_share_the_friend_partition_and_keep_their_own_identity_scope()
    {
        foreach (var userId in new[] { Guid.NewGuid(), Guid.NewGuid() })
        {
            var scope = new TenantContext();
            scope.SetOrganization(userId);
            var resolved = PersonalFriendScopeAttribute.Resolve(Request(userId, userId, true), scope);
            resolved.OrganizationId.Should().Be(PersonalFriendScopeAttribute.PartitionId);
            resolved.IsPlatformWide.Should().BeFalse();
            scope.OrganizationId.Should().Be(userId);
        }
    }

    [Test]
    public void Company_scope_unmarked_endpoints_and_mismatched_claims_keep_the_original_partition()
    {
        var userId = Guid.NewGuid();
        var company = Guid.NewGuid();
        var personalScope = new TenantContext();
        personalScope.SetOrganization(userId);
        var companyScope = new TenantContext();
        companyScope.SetOrganization(company);
        PersonalFriendScopeAttribute.Resolve(Request(userId, company, true), companyScope).Should().BeSameAs(companyScope);
        PersonalFriendScopeAttribute.Resolve(Request(userId, company, true), personalScope).Should().BeSameAs(personalScope);
        PersonalFriendScopeAttribute.Resolve(Request(userId, userId, false), personalScope).Should().BeSameAs(personalScope);
    }

    private static HttpContext Request(Guid userId, Guid signedScope, bool isFriendEndpoint)
    {
        var request = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()), new Claim("org_id", signedScope.ToString())
            ], "Bearer"))
        };
        request.SetEndpoint(new Endpoint(null, isFriendEndpoint
            ? new EndpointMetadataCollection(new PersonalFriendScopeAttribute()) : EndpointMetadataCollection.Empty, "test"));
        return request;
    }
}
