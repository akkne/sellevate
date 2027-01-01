using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Identity.Features.Auth.Models;
using Sellevate.Identity.Features.Membership.Models;
using Sellevate.Identity.Features.Organizations.Models;
using Sellevate.Identity.Features.Organizations.Services.Implementation;
using Sellevate.Identity.Infrastructure.Data;
using Sellevate.Identity.Tests.Helpers;

namespace Sellevate.Identity.Tests.Integration;

[TestFixture]
[Category("Integration")]
public class OrganizationBootstrapFlowTests
{
    private static TestWebApplicationFactory Factory => IntegrationTestSetup.Factory;
    private static Guid PlatformOwnerId => IntegrationTestSetup.PlatformOwnerId;
    private static string UniqueEmail() => $"bootstrap-{Guid.NewGuid():N}@test.com";

    private static async Task<IdentityBootstrapInvite> BootstrapAsync(
        Guid organizationId, Guid actorUserId, string? email = null, string? role = null,
        string organizationName = "Fresh Customer", string organizationSlug = "fresh-customer")
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var bootstrap = scope.ServiceProvider.GetRequiredService<IIdentityBootstrap>();
        return await bootstrap.BootstrapAdministratorAsync(
            organizationId, organizationName, organizationSlug, email ?? UniqueEmail(), role, actorUserId);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Internal_routes_are_not_exposed_even_with_a_service_header(bool includeHeader)
    {
        using var client = Factory.CreateAuthenticatedClient(
            PlatformOwnerId, "platform@test.com", "Platform", UserRole.SuperAdmin, Guid.NewGuid());
        if (includeHeader)
        {
            client.DefaultRequestHeaders.Add("X-Internal-Service-Secret", "legacy");
        }

        var bootstrap = await client.PostAsJsonAsync(
            $"/internal/organizations/{Guid.NewGuid()}/bootstrap-admin", new { actorUserId = PlatformOwnerId });
        bootstrap.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.GetAsync("/internal/memberships/active")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.GetAsync("/internal/memberships/friend-directory")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task BootstrapAdministrator_WithNoOrganizationReplicaYet_StillSucceeds()
    {
        var organizationId = Guid.NewGuid();
        var result = await BootstrapAsync(organizationId, PlatformOwnerId,
            organizationName: "Never Replicated Yet", organizationSlug: "never-replicated-yet");

        result.InviteId.Should().NotBeEmpty();
        await using var scope = Factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var replica = await database.OrganizationReplicas.FindAsync(organizationId);
        replica.Should().NotBeNull();
        replica!.Name.Should().Be("Never Replicated Yet");
        replica.Slug.Should().Be("never-replicated-yet");
    }

    [TestCase(UserRole.Admin)]
    [TestCase(UserRole.User)]
    public async Task A_non_superadmin_cannot_write_a_replica_or_invite(UserRole role)
    {
        var organizationId = Guid.NewGuid();
        var actor = await TestUserSeeder.SeedUserAsync(Factory, UniqueEmail(), platformRole: role);

        var action = () => BootstrapAsync(organizationId, actor.Id);

        await action.Should().ThrowAsync<UnauthorizedAccessException>();
        await AssertNoProvisioningAsync(organizationId);
    }

    [Test]
    public async Task Unknown_actors_cannot_write_a_replica_or_invite()
    {
        var organizationId = Guid.NewGuid();
        var action = () => BootstrapAsync(organizationId, Guid.NewGuid());

        await action.Should().ThrowAsync<UnauthorizedAccessException>();
        await AssertNoProvisioningAsync(organizationId);
    }

    [Test]
    public async Task Bootstrap_cannot_reactivate_a_suspended_organization()
    {
        var organizationId = Guid.NewGuid();
        await TestOrganizationSeeder.SeedOrganizationAsync(
            Factory, organizationId, "Suspended", OrganizationReplicaStatus.Suspended);

        var action = () => BootstrapAsync(organizationId, PlatformOwnerId);

        await action.Should().ThrowAsync<UnauthorizedAccessException>();
        await WithOrganizationScopeAsync(organizationId, async database =>
        {
            var replica = await database.OrganizationReplicas.SingleAsync(row => row.OrganizationId == organizationId);
            replica.Name.Should().Be("Suspended");
            replica.Status.Should().Be(OrganizationReplicaStatus.Suspended);
            (await database.Invites.AnyAsync()).Should().BeFalse();
        });
    }

    [Test]
    public async Task An_active_administrator_does_not_prevent_inviting_another_one()
    {
        var organizationId = Guid.NewGuid();
        await TestUserSeeder.SeedUserAsync(Factory, UniqueEmail(), "Sitting Admin",
            organizationId: organizationId, organizationRole: OrgRole.TenancySuperAdmin);

        var invite = await BootstrapAsync(organizationId, PlatformOwnerId, role: nameof(OrgRole.TenancyAdmin));

        await WithOrganizationScopeAsync(organizationId, async database =>
        {
            var stored = await database.Invites.SingleAsync();
            stored.Id.Should().Be(invite.InviteId);
            stored.Role.Should().Be(OrgRole.TenancyAdmin);
        });
    }

    [Test]
    public async Task A_retry_with_the_same_normalized_address_returns_the_existing_invite()
    {
        var organizationId = Guid.NewGuid();
        var email = UniqueEmail();
        var first = await BootstrapAsync(organizationId, PlatformOwnerId, email);
        var second = await BootstrapAsync(organizationId, PlatformOwnerId, " " + email.ToUpperInvariant() + " ");

        second.InviteId.Should().Be(first.InviteId);
        second.Email.Should().Be(email);
        await WithOrganizationScopeAsync(organizationId, async database =>
            (await database.Invites.CountAsync()).Should().Be(1));
    }

    [Test]
    public async Task Another_pending_address_receives_a_different_invite()
    {
        var organizationId = Guid.NewGuid();
        var first = await BootstrapAsync(organizationId, PlatformOwnerId);
        var second = await BootstrapAsync(organizationId, PlatformOwnerId);

        second.InviteId.Should().NotBe(first.InviteId);
        await WithOrganizationScopeAsync(organizationId, async database =>
            (await database.Invites.CountAsync()).Should().Be(2));
    }

    [TestCase("Manager", "admin@example.com", "Organization", "slug")]
    [TestCase(null, "invalid-email", "Organization", "slug")]
    [TestCase(null, "admin@example.com", " ", "slug")]
    [TestCase(null, "admin@example.com", "Organization", " ")]
    public async Task Invalid_input_is_rejected_before_writing(
        string? role, string email, string organizationName, string organizationSlug)
    {
        var organizationId = Guid.NewGuid();
        var action = () => BootstrapAsync(
            organizationId, PlatformOwnerId, email, role, organizationName, organizationSlug);

        await action.Should().ThrowAsync<ArgumentException>();
        await AssertNoProvisioningAsync(organizationId);
    }

    [Test]
    public async Task A_default_invite_grants_the_tenancy_superadmin_role_and_records_the_actor()
    {
        var organizationId = Guid.NewGuid();

        await BootstrapAsync(organizationId, PlatformOwnerId);

        await WithOrganizationScopeAsync(organizationId, async database =>
        {
            var invite = await database.Invites.SingleAsync();
            invite.Role.Should().Be(OrgRole.TenancySuperAdmin);
            invite.InvitedBy.Should().Be(PlatformOwnerId);
        });
    }

    [Test]
    public async Task A_mail_failure_after_commit_still_returns_the_persisted_invitation()
    {
        var organizationId = Guid.NewGuid();
        var recipient = UniqueEmail();
        var log = new RecordingLog();
        Factory.EmailSender.ExceptionToThrowOnNextSend =
            new InvalidOperationException($"Delivery to {recipient} failed for /invite/private-token");
        await using var scope = Factory.Services.CreateAsyncScope();
        var bootstrap = ActivatorUtilities.CreateInstance<OrganizationBootstrapService>(
            scope.ServiceProvider, log.For<OrganizationBootstrapService>());

        var result = await bootstrap.BootstrapAdministratorAsync(
            organizationId, "Fresh Customer", "fresh-customer", recipient, null, PlatformOwnerId);

        result.Email.Should().Be(recipient);
        log.Exceptions.Should().BeEmpty();
        log.Text.Should().Contain(nameof(InvalidOperationException)).And.Contain($"OrganizationId={organizationId}")
            .And.Contain($"ActorId={PlatformOwnerId}").And.NotContain(recipient).And.NotContain("private-token");
        await WithOrganizationScopeAsync(organizationId, async database =>
            (await database.Invites.SingleAsync()).Id.Should().Be(result.InviteId));
    }

    private static Task AssertNoProvisioningAsync(Guid organizationId)
        => WithOrganizationScopeAsync(organizationId, async database =>
        {
            (await database.OrganizationReplicas.AnyAsync(row => row.OrganizationId == organizationId))
                .Should().BeFalse();
            (await database.Invites.AnyAsync()).Should().BeFalse();
        });

    // The invite RLS policy only sees SET LOCAL app.organization_id inside a transaction.
    private static async Task WithOrganizationScopeAsync(Guid organizationId, Func<IdentityDbContext, Task> action)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(organizationId);
        var database = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();

        await using var transaction = await database.Database.BeginTransactionAsync();
        await action(database);
        await transaction.CommitAsync();
    }
}
