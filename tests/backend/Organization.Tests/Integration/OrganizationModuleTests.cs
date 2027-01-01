using System.Collections.Concurrent;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Email.Abstract;
using Sellevate.BuildingBlocks.Email.Models;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Organization.Eventing;
using Sellevate.Organization.Features.DemoRequests.Exceptions;
using Sellevate.Organization.Features.DemoRequests.Models;
using Sellevate.Organization.Features.DemoRequests.Services.Abstract;
using Sellevate.Organization.Features.Organizations.Exceptions;
using Sellevate.Organization.Features.Organizations.Models;
using Sellevate.Organization.Features.Organizations.Services.Abstract;
using Sellevate.Organization.Infrastructure.Data;

namespace Sellevate.Organization.Tests.Integration;

[Category("Integration")]
[TestFixture]
public sealed class OrganizationModuleTests : OrganizationPostgresFixture
{
    [Test]
    public async Task Platform_registry_changes_reach_the_projection_in_the_same_transaction_without_a_tenant()
    {
        var seen = new List<string>();
        var projection = new Observer(async (envelope, services, token) =>
        {
            var database = services.GetRequiredService<OrganizationDbContext>();
            database.Database.CurrentTransaction.Should().NotBeNull();
            var organizationId = envelope.Type switch
            {
                Topics.OrganizationCreated => envelope.DataAs<OrganizationCreatedEvent>()!.OrganizationId,
                Topics.OrganizationSuspended => envelope.DataAs<OrganizationSuspendedEvent>()!.OrganizationId,
                _ => envelope.DataAs<OrganizationUpdatedEvent>()!.OrganizationId,
            };
            var row = await database.Organizations.SingleAsync(item => item.Id == organizationId, token);
            seen.Add($"{envelope.Type}/{row.Name}/{row.Status}");
        });
        await using var provider = CreateProvider(handler: projection);
        await using var scope = RequestScope(provider);
        var registry = scope.ServiceProvider.GetRequiredService<IOrganizationService>();
        var created = await registry.CreateOrganizationAsync(new("Acme", Guid.NewGuid().ToString("N")));
        await registry.UpdateOrganizationAsync(created.Id, new("Beta", created.Slug));
        await registry.SuspendOrganizationAsync(created.Id);
        await registry.ReactivateOrganizationAsync(created.Id);

        seen.Should().Equal("organization.created/Acme/Active", "organization.updated/Beta/Active",
            "organization.suspended/Beta/Suspended", "organization.updated/Beta/Active");
        scope.ServiceProvider.GetRequiredService<ITenantContext>().OrganizationId.Should().BeNull();
    }

    [Test]
    public async Task Profile_projection_inherits_the_exact_tenant_and_a_failure_rolls_back_the_source()
    {
        var tenant = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();
        var projection = new Observer(async (envelope, services, token) =>
        {
            var database = services.GetRequiredService<OrganizationDbContext>();
            database.Database.CurrentTransaction.Should().NotBeNull();
            services.GetRequiredService<ITenantContext>().OrganizationId.Should().Be(tenant);
            envelope.OrganizationId.Should().Be(tenant);
            envelope.DataAs<OrganizationProfileUpdatedEvent>()!.OrganizationId.Should().Be(tenant);
            var row = await database.OrganizationProfiles.SingleAsync(token);
            row.OrganizationId.Should().Be(tenant);
            if (row.Product == "rollback")
            {
                throw new ProjectionException();
            }
        });
        await using var provider = CreateProvider(handler: projection);
        await using (var first = RequestScope(provider, "User", tenant, "TenancyAdmin"))
        {
            var service = first.ServiceProvider.GetRequiredService<IOrganizationProfileService>();
            await service.UpsertProfileAsync(new("original", null, null, null, null, null, null));
        }

        await using (var failing = RequestScope(provider, "User", tenant, "TenancyAdmin"))
        {
            var service = failing.ServiceProvider.GetRequiredService<IOrganizationProfileService>();
            Func<Task> change = () => service.PatchProfileAsync(new("rollback", null, null, null, null, null, null));
            await change.Should().ThrowAsync<ProjectionException>();
        }

        await using var reader = RequestScope(provider, "User", tenant);
        var profile = await reader.ServiceProvider.GetRequiredService<IOrganizationProfileService>().GetProfileAsync();
        profile!.Product.Should().Be("original");

        await using var outsider = RequestScope(provider, "User", otherTenant);
        var database = outsider.ServiceProvider.GetRequiredService<OrganizationDbContext>();
        await using var transaction = await database.Database.BeginTransactionAsync();
        (await database.OrganizationProfiles.IgnoreQueryFilters().AnyAsync(row => row.OrganizationId == tenant))
            .Should().BeFalse("RLS applies independently of EF query filters");
    }

    [Test]
    public async Task Concurrent_first_patches_keep_both_fields()
    {
        var tenant = Guid.NewGuid();
        await using var provider = CreateProvider();
        async Task EditAsync(string? product, string? tone)
        {
            await using var scope = RequestScope(provider, "User", tenant, "TenancyAdmin");
            var service = scope.ServiceProvider.GetRequiredService<IOrganizationProfileService>();
            await service.PatchProfileAsync(new(product, null, null, null, tone, null, null));
        }

        await Task.WhenAll(EditAsync("Customer platform", null), EditAsync(null, "Warm"));

        await using var reader = RequestScope(provider, "User", tenant);
        var profile = await reader.ServiceProvider.GetRequiredService<IOrganizationProfileService>().GetProfileAsync();
        profile!.Product.Should().Be("Customer platform");
        profile.Tone.Should().Be("Warm");
    }

    [Test]
    public async Task A_missing_tenant_or_a_missing_role_cannot_be_substituted_for_profile_and_registry_writes()
    {
        await using var provider = CreateProvider();
        await using var platform = RequestScope(provider);
        await using var user = RequestScope(provider, "User", Guid.NewGuid());
        var profile = new UpdateOrganizationProfileRequestDto("Test", null, null, null, null, null, null);
        Func<Task> missingTenant = () => platform.ServiceProvider.GetRequiredService<IOrganizationProfileService>()
            .UpsertProfileAsync(profile);
        Func<Task> missingAdmin = () => user.ServiceProvider.GetRequiredService<IOrganizationProfileService>()
            .UpsertProfileAsync(profile);
        Func<Task> missingPlatform = () => user.ServiceProvider.GetRequiredService<IOrganizationService>()
            .CreateOrganizationAsync(new("Denied", null));
        await missingTenant.Should().ThrowAsync<OrganizationAccessDeniedException>();
        await missingAdmin.Should().ThrowAsync<OrganizationAccessDeniedException>();
        await missingPlatform.Should().ThrowAsync<OrganizationAccessDeniedException>();
    }

    [Test]
    public async Task Only_platform_administrators_can_review_leads_and_concurrent_approval_notifies_once()
    {
        var sender = Substitute.For<IEmailSender>();
        await using var provider = CreateProvider(sender: sender);
        var lead = await SeedLeadAsync(provider);
        await using var outsider = RequestScope(provider, "User", Guid.NewGuid(), "TenancySuperAdmin");
        var service = outsider.ServiceProvider.GetRequiredService<IDemoRequestService>();
        Func<Task> read = () => service.ListDemoRequestsAsync();
        Func<Task> write = () => service.UpdateStatusAsync(lead.Id, DemoRequestStatus.Approved);
        await read.Should().ThrowAsync<OrganizationAccessDeniedException>();
        await write.Should().ThrowAsync<OrganizationAccessDeniedException>();

        async Task ApproveAsync()
        {
            await using var admin = RequestScope(provider, "Admin");
            var requests = admin.ServiceProvider.GetRequiredService<IDemoRequestService>();
            await requests.UpdateStatusAsync(lead.Id, DemoRequestStatus.Approved);
        }

        await Task.WhenAll(ApproveAsync(), ApproveAsync());
        await sender.Received(1).SendEmailAsync(
            Arg.Is<EmailMessage>(mail => mail.RecipientEmail == lead.WorkEmail), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Failed_projection_rolls_back_the_lead_and_organization_before_inviting()
    {
        var identity = Substitute.For<IIdentityBootstrap>();
        var projection = new Observer((_, _, _) => throw new ProjectionException());
        await using var provider = CreateProvider(identity, projection);
        var lead = await SeedLeadAsync(provider);
        Func<Task> provision = () => ProvisionAsync(provider, lead.Id, Actor);

        await provision.Should().ThrowAsync<ProjectionException>();
        await using var scope = RequestScope(provider);
        var db = scope.ServiceProvider.GetRequiredService<OrganizationDbContext>();
        (await db.Organizations.AnyAsync(item => item.Name == lead.CompanyName)).Should().BeFalse();
        (await db.DemoRequests.SingleAsync(item => item.Id == lead.Id)).OrganizationId.Should().BeNull();
        await identity.DidNotReceiveWithAnyArgs().BootstrapAdministratorAsync(
            default, default!, default!, default!, default, default, default);
    }

    [Test]
    public async Task A_forged_subject_or_a_demoted_user_cannot_create_an_organization()
    {
        var identity = Substitute.For<IIdentityBootstrap>();
        identity.EnsureAuthorizedAsync(Actor, Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new UnauthorizedAccessException()));
        await using var provider = CreateProvider(identity);
        var lead = await SeedLeadAsync(provider);

        Func<Task> forged = () => ProvisionAsync(provider, lead.Id, Guid.NewGuid());
        Func<Task> demoted = () => ProvisionAsync(provider, lead.Id, Actor);
        await forged.Should().ThrowAsync<OrganizationAccessDeniedException>();
        await demoted.Should().ThrowAsync<OrganizationAccessDeniedException>();
        await identity.Received(1).EnsureAuthorizedAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());

        await using var scope = RequestScope(provider);
        var db = scope.ServiceProvider.GetRequiredService<OrganizationDbContext>();
        (await db.Organizations.AnyAsync(item => item.Name == lead.CompanyName)).Should().BeFalse();
    }

    [Test]
    public async Task Concurrent_provisioning_issues_only_one_invitation_even_while_the_first_call_is_waiting()
    {
        var identity = Substitute.For<IIdentityBootstrap>();
        var issued = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        identity.BootstrapAdministratorAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string?>(), Actor, Arg.Any<CancellationToken>())
            .Returns(async info =>
            {
                issued.TrySetResult();
                await finish.Task.WaitAsync(TimeSpan.FromSeconds(10));
                return new IdentityBootstrapInvite(Guid.NewGuid(), (string)info[3], DateTime.UtcNow.AddDays(1));
            });
        await using var provider = CreateProvider(identity);
        var lead = await SeedLeadAsync(provider);
        var first = ProvisionAsync(provider, lead.Id, Actor);
        await issued.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // A cancelled database wait must release the second host's local gate. The next
        // request on that host still has to wait for the first host's session lock.
        await using var secondHost = CreateProvider(identity);
        Task<DemoRequestProvisioningResultDto?> second;
        try
        {
            using var cancellation = new CancellationTokenSource();
            var interrupted = ProvisionAsync(secondHost, lead.Id, Actor, cancellation.Token);
            await WaitForContendedAdvisoryLockAsync();
            cancellation.Cancel();
            Func<Task> cancelled = () => interrupted;
            await cancelled.Should().ThrowAsync<OperationCanceledException>();

            second = ProvisionAsync(secondHost, lead.Id, Actor);
            await WaitForContendedAdvisoryLockAsync();
        }
        finally
        {
            finish.TrySetResult();
        }

        var results = await Task.WhenAll(first, second);

        results.Select(item => item!.InviteId).Distinct().Should().ContainSingle();
        results.Select(item => item!.Organization.Id).Distinct().Should().ContainSingle();
        results.Select(item => item!.AlreadyProvisioned).Should().Equal(false, true);
        await identity.Received(1).BootstrapAdministratorAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), lead.WorkEmail,
            Arg.Any<string?>(), Actor, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Concurrent_leads_share_one_runtime_connection_and_at_most_one_extra_lock_session()
    {
        const int requestCount = 8;
        var identity = Substitute.For<IIdentityBootstrap>();
        await using var host = CreateProvider(identity, singleConnectionPool: true);
        var runtime = PostgresConnectionStrings.Workload(host.GetRequiredService<IConfiguration>(), system: false);
        var settings = new NpgsqlConnectionStringBuilder(runtime);
        settings.Pooling.Should().BeTrue();
        settings.MaxPoolSize.Should().Be(1);
        var leads = await Task.WhenAll(Enumerable.Range(0, requestCount).Select(_ => SeedLeadAsync(host)));
        var identityConnections = new ConcurrentBag<int>();
        var inviting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // Model the two separate database calls from Identity using the exact shared role and pool.
        async Task ReadAsIdentityAsync()
        {
            await using var connection = new NpgsqlConnection(runtime);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("SELECT pg_backend_pid()", connection);
            identityConnections.Add((int)(await command.ExecuteScalarAsync())!);
        }

        identity.EnsureAuthorizedAsync(Actor, Arg.Any<CancellationToken>()).Returns(_ => ReadAsIdentityAsync());
        identity.BootstrapAdministratorAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string?>(), Actor, Arg.Any<CancellationToken>())
            .Returns(async info =>
            {
                await ReadAsIdentityAsync();
                inviting.TrySetResult();
                await finish.Task.WaitAsync(TimeSpan.FromSeconds(10));
                return new IdentityBootstrapInvite(Guid.NewGuid(), (string)info[3], DateTime.UtcNow.AddDays(1));
            });

        var pending = Task.WhenAll(leads.Select(lead => ProvisionAsync(host, lead.Id, Actor)));
        try
        {
            await inviting.Task.WaitAsync(TimeSpan.FromSeconds(5));
            using var cancellation = new CancellationTokenSource();
            var waiting = ProvisionAsync(host, leads[0].Id, Actor, cancellation.Token);
            cancellation.Cancel();
            Func<Task> cancelled = () => waiting;
            await cancelled.Should().ThrowAsync<OperationCanceledException>();

            // All remaining requests are waiting locally. A spare runtime checkout must succeed
            // even while the first invitation is paused and its advisory lock is held.
            await using var probe = new NpgsqlConnection(runtime);
            await probe.OpenAsync();
            await using var count = new NpgsqlCommand("""
                SELECT count(*)::int FROM pg_stat_activity
                WHERE datname = current_database() AND usename = current_user
                """, probe);
            (await count.ExecuteScalarAsync()).Should().Be(2);
        }
        finally
        {
            finish.TrySetResult();
        }

        var results = await pending.WaitAsync(TimeSpan.FromSeconds(15));
        results.Select(row => row!.InviteId).Distinct().Should().HaveCount(requestCount);
        results.Select(row => row!.Organization.Id).Distinct().Should().HaveCount(requestCount);

        await using var scope = RequestScope(host);
        var database = scope.ServiceProvider.GetRequiredService<OrganizationDbContext>();
        var backend = await database.Database.SqlQueryRaw<int>("SELECT pg_backend_pid() AS \"Value\"").SingleAsync();
        identityConnections.Should().HaveCount(2 * requestCount).And.OnlyContain(id => id == backend);
    }

    [Test]
    public async Task Invite_failure_releases_the_lock_and_retry_uses_the_same_organization_and_recipient()
    {
        var identity = Substitute.For<IIdentityBootstrap>();
        var inviteId = Guid.NewGuid();
        identity.BootstrapAdministratorAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string?>(), Actor, Arg.Any<CancellationToken>())
            .Returns(
                _ => Task.FromException<IdentityBootstrapInvite>(new TimeoutException()),
                call => Task.FromResult(new IdentityBootstrapInvite(inviteId, (string)call[3], DateTime.UtcNow.AddDays(1))));
        await using var provider = CreateProvider(identity);
        var lead = await SeedLeadAsync(provider);

        Func<Task> provision = () => ProvisionAsync(provider, lead.Id, Actor);
        var failure = await provision.Should().ThrowAsync<DemoRequestInviteFailedException>();
        var organizationId = failure.Which.OrganizationId;

        await using (var retry = RequestScope(provider))
        {
            var service = retry.ServiceProvider.GetRequiredService<IDemoRequestProvisioningService>();
            var result = await service.ProvisionAsync(
                lead.Id, new("Another company", null, "different@example.test", null), Actor)
                .WaitAsync(TimeSpan.FromSeconds(5));
            result!.Organization.Id.Should().Be(organizationId);
            result.Organization.Name.Should().Be(lead.CompanyName);
            result.InviteEmail.Should().Be(lead.WorkEmail);
            result.InviteId.Should().Be(inviteId);
        }

        var replay = await ProvisionAsync(provider, lead.Id, Actor);
        replay!.AlreadyProvisioned.Should().BeTrue();
        replay.InviteId.Should().Be(inviteId);
        await identity.Received(2).BootstrapAdministratorAsync(
            organizationId, lead.CompanyName, Arg.Any<string>(), lead.WorkEmail,
            Arg.Any<string?>(), Actor, Arg.Any<CancellationToken>());
    }

    private static async Task<DemoRequest> SeedLeadAsync(IServiceProvider provider)
    {
        await using var scope = RequestScope(provider);
        var db = scope.ServiceProvider.GetRequiredService<OrganizationDbContext>();
        var lead = new DemoRequest
        {
            Id = Guid.NewGuid(),
            CompanyName = Guid.NewGuid().ToString("N"),
            FullName = "Sample",
            Phone = "+7 900 000-00-00",
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            ConsentGivenAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        db.DemoRequests.Add(lead);
        await db.SaveChangesAsync();
        return lead;
    }

    private static async Task<DemoRequestProvisioningResultDto?> ProvisionAsync(
        IServiceProvider provider, Guid id, Guid actor, CancellationToken cancellationToken = default)
    {
        await using var scope = RequestScope(provider);
        var service = scope.ServiceProvider.GetRequiredService<IDemoRequestProvisioningService>();
        return await service.ProvisionAsync(id, new(null, null, null, null), actor, cancellationToken);
    }

    private sealed class ProjectionException : Exception;

    private sealed class Observer(Func<EventEnvelope, IServiceProvider, CancellationToken, Task> handle) : LocalEventHandler
    {
        protected override bool RequiresOrganization => false;

        protected override IReadOnlyCollection<string> Topics =>
        [
            BuildingBlocks.Eventing.Topics.OrganizationCreated,
            BuildingBlocks.Eventing.Topics.OrganizationUpdated,
            BuildingBlocks.Eventing.Topics.OrganizationSuspended,
            BuildingBlocks.Eventing.Topics.OrganizationProfileUpdated,
        ];

        protected override Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken cancellationToken)
            => handle(envelope, scopedServices, cancellationToken);
    }
}
