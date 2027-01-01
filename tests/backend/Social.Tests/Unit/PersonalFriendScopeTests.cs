using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Social.Features.Friends;
using Sellevate.Social.Features.Friends.Services.Abstract;
using Sellevate.Social.Infrastructure.Identity;

namespace Sellevate.Social.Tests.Unit;

[TestFixture]
public sealed class PersonalFriendScopeTests
{
    [Test]
    public void Two_personal_accounts_share_the_friend_partition_and_keep_their_own_identity_scope()
    {
        var services = new ServiceCollection()
            .AddHttpContextAccessor().AddSellevateTenancy()
            .AddFriendFeatureServices();
        using var provider = services.BuildServiceProvider();
        foreach (var userId in new[] { Guid.NewGuid(), Guid.NewGuid() })
        {
            using var requestScope = provider.CreateScope();
            var scope = requestScope.ServiceProvider.GetRequiredService<TenantContext>();
            var accessor = requestScope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
            accessor.HttpContext = Request(userId, userId, true);
            scope.SetOrganization(userId);
            var resolved = requestScope.ServiceProvider
                .GetRequiredKeyedService<ITenantContext>(PersonalFriendScopeAttribute.StorageKey);
            requestScope.ServiceProvider.GetRequiredService<ITenantContext>().Should().BeSameAs(scope);
            accessor.HttpContext = null;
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

    [Test]
    public async Task Team_friend_endpoint_can_open_a_personal_session_without_changing_the_signed_scope()
    {
        var directory = Substitute.For<IIdentityDirectory>();
        var services = new ServiceCollection().AddHttpContextAccessor().AddSellevateTenancy().AddFriendFeatureServices()
            .AddSingleton(directory).AddScoped<IFriendDirectory, FriendDirectoryAdapter>();
        using var provider = services.BuildServiceProvider();
        using var requestScope = provider.CreateScope();
        var request = requestScope.ServiceProvider;
        var company = Guid.NewGuid();
        var user = Guid.NewGuid();
        var accessor = request.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = Request(user, company, true);
        try
        {
            request.GetRequiredService<TenantContext>().SetOrganization(company);
            var workspace = request.GetRequiredService<PersonalWorkspace>();
            var friend = Guid.NewGuid();
            using var timeout = new CancellationTokenSource();
            directory.FindFriendsAsync(user, "@ник", friend, timeout.Token, true, true)
                .Returns(new[] { new IdentityPerson(friend, "Имя", "ник") });
            var result = await workspace.Get<IFriendDirectory>().FindAsync(user, "@ник", friend, timeout.Token, true);
            result.Should().ContainSingle().Which.Should().Be(new DirectoryPerson(friend, "Имя", "ник"));
            workspace.Get<ITenantContext>().OrganizationId.Should().Be(company);
            workspace.Get<TenantContext>().OrganizationId.Should().Be(company);
            request.GetRequiredService<ITenantContext>().OrganizationId.Should().Be(company);
            accessor.HttpContext = Request(user, company, false);
            workspace.Available.Should().BeFalse();
        }
        finally
        {
            accessor.HttpContext = null;
        }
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
