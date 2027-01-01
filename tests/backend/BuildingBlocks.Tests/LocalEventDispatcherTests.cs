using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.BuildingBlocks.Tests;

[TestFixture]
public sealed class LocalEventDispatcherTests
{
    private sealed class TenantRow : ITenantScoped
    {
        public Guid Id { get; set; }
        public Guid OrganizationId { get; set; }
    }

    private sealed class TestContext(DbContextOptions<TestContext> options) : DbContext(options)
    {
        public DbSet<TenantRow> Rows => Set<TenantRow>();
    }

    private sealed record PersonalMessage(Guid RecipientId) : IPersonalNotification;

    private static ServiceProvider Build(params LocalEventHandler[] handlers)
    {
        var configuration = new ConfigurationBuilder().Build();
        var database = Guid.NewGuid().ToString();
        var services = new ServiceCollection()
            .AddSellevateTenancy()
            .AddSellevateEventing(configuration)
            .AddModuleDbContext<TestContext>((provider, options) => options.UseInMemoryDatabase(database)
                .AddInterceptors(provider.GetRequiredService<TenantSaveChangesInterceptor>()));
        foreach (var handler in handlers)
        {
            services.AddSingleton(handler);
        }

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    [Test]
    public async Task Raise_UsesRequestTenantAndDispatchesOnlyOnceAfterSaveInAFreshScope()
    {
        var organizationId = Guid.NewGuid();
        var calls = new List<(EventEnvelope Envelope, ITenantContext Tenant)>();
        await using var provider = Build(new TestEventHandler(Topics.UserUpdated, (envelope, services, _) =>
        {
            calls.Add((envelope, services.GetRequiredService<ITenantContext>()));
            return Task.CompletedTask;
        }));
        await using var scope = provider.CreateAsyncScope();
        var tenant = scope.ServiceProvider.GetRequiredService<TenantContext>();
        tenant.SetOrganization(organizationId);
        var events = scope.ServiceProvider.GetRequiredService<IModuleEvents>();
        var context = scope.ServiceProvider.GetRequiredService<TestContext>();
        events.Raise(Topics.UserUpdated, new { Name = "Анна" });
        calls.Should().BeEmpty();

        await context.SaveChangesAsync();
        await context.SaveChangesAsync();

        var call = calls.Should().ContainSingle().Subject;
        call.Tenant.Should().NotBeSameAs(tenant);
        call.Tenant.OrganizationId.Should().Be(organizationId);
        call.Envelope.OrganizationId.Should().Be(organizationId);
        call.Envelope.Data.GetProperty("name").GetString().Should().Be("Анна");
    }

    [Test]
    public async Task RejectedTenantWrite_DoesNotLeaveEventsForAnUnrelatedSave()
    {
        var calls = 0;
        await using var provider = Build(new TestEventHandler(Topics.UserUpdated, (_, _, _) =>
        {
            calls++;
            return Task.CompletedTask;
        }));
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(Guid.NewGuid());
        var context = scope.ServiceProvider.GetRequiredService<TestContext>();
        context.Rows.Add(new TenantRow { OrganizationId = Guid.NewGuid() });
        scope.ServiceProvider.GetRequiredService<IModuleEvents>().Raise(Topics.UserUpdated, Guid.NewGuid());
        var save = () => context.SaveChangesAsync();
        await save.Should().ThrowAsync<CrossTenantWriteException>();
        context.ChangeTracker.Clear();
        await context.SaveChangesAsync();
        calls.Should().Be(0);
    }

    [Test]
    public async Task DirectPublisher_WithOnlyExternalEffects_UsesRecipientScopeWithoutPostgres()
    {
        var calls = new List<(EventEnvelope Envelope, ITenantContext Tenant)>();
        await using var provider = Build(new TestEventHandler(Topics.FriendRequestReceived, (envelope, services, _) =>
        {
            calls.Add((envelope, services.GetRequiredService<ITenantContext>()));
            return Task.CompletedTask;
        }, afterCommit: true));
        await using var scope = provider.CreateAsyncScope();
        var tenant = scope.ServiceProvider.GetRequiredService<TenantContext>();
        var actor = Guid.NewGuid();
        tenant.SetOrganization(actor);
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
        var recipients = new[] { Guid.NewGuid(), Guid.NewGuid() };
        foreach (var id in recipients)
        {
            await publisher.PublishAsync(Topics.FriendRequestReceived, new PersonalMessage(id),
                version: 2, organizationId: id);
        }

        calls.Select(call => call.Tenant.OrganizationId).Should().Equal(recipients.Cast<Guid?>());
        calls.Select(call => call.Envelope.EventId).Should().OnlyHaveUniqueItems();
        calls.Should().OnlyContain(call => call.Envelope.Type == Topics.FriendRequestReceived && call.Envelope.Version == 2);
        tenant.OrganizationId.Should().Be(actor);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public async Task DirectPublisher_RequiresAnEventTypeEvenWithoutSubscribers(string? type)
    {
        await using var provider = Build();
        await using var scope = provider.CreateAsyncScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
        var publish = () => publisher.PublishAsync(type!, new { });
        await publish.Should().ThrowAsync<ArgumentException>();
    }

    [Test]
    public async Task Foreign_tenant_is_rejected_for_ordinary_effects_and_mismatched_personal_recipients()
    {
        await using var provider = Build();
        await using var scope = provider.CreateAsyncScope();
        var actor = Guid.NewGuid();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(actor);
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
        var events = scope.ServiceProvider.GetRequiredService<IModuleEvents>();
        var destination = Guid.NewGuid();
        var publish = () => publisher.PublishAsync(Topics.CompanyFollowUpDue,
            new PersonalMessage(destination), organizationId: destination);
        await publish.Should().ThrowAsync<InvalidOperationException>();
        Action raise = () => events.Raise(Topics.ChatMessageSent, new PersonalMessage(actor), destination);
        raise.Should().Throw<InvalidOperationException>();
        Action forged = () => events.Raise(Topics.ChatMessageSent, new { RecipientId = destination }, destination);
        forged.Should().Throw<InvalidOperationException>();
    }

    [Test]
    public async Task MissingTenant_IsRejectedBeforeTheFirstSubscriberRuns()
    {
        var count = 0;
        Task Count(EventEnvelope _, IServiceProvider services, CancellationToken cancellationToken)
        {
            count++;
            return Task.CompletedTask;
        }

        await using var provider = Build(
            new TestEventHandler(Topics.LessonCompleted, Count, afterCommit: true, requiresOrganization: false),
            new TestEventHandler(Topics.LessonCompleted, Count, afterCommit: true));
        await using var scope = provider.CreateAsyncScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
        var act = () => publisher.PublishAsync(Topics.LessonCompleted, new { });
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Organization context*");
        count.Should().Be(0);
    }

    [Test]
    public async Task ExternalFailureWithoutSqlCommit_PropagatesToCaller()
    {
        await using var provider = Build(new TestEventHandler(Topics.CompanyFollowUpDue,
            (_, _, _) => throw new TimeoutException(), afterCommit: true));
        await using var scope = provider.CreateAsyncScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
        var act = () => publisher.PublishAsync(Topics.CompanyFollowUpDue,
            new { }, organizationId: Guid.NewGuid());
        await act.Should().ThrowAsync<TimeoutException>();
    }
}
