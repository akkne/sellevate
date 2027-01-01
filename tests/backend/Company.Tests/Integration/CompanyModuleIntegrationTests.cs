using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Company.Eventing;
using Sellevate.Company.Features.Companies.FollowUpReminders;
using Sellevate.Company.Features.Companies.Models;
using Sellevate.Company.Features.Companies.Services.Abstract;
using Sellevate.Company.Infrastructure.Data;
using AiContracts = Sellevate.BuildingBlocks.Contracts.Ai;

namespace Sellevate.Company.Tests.Integration;

public partial class CompanyTenantIsolationIntegrationTests
{
    [TestCase(PersonaDifficulty.Easy)]
    [TestCase(PersonaDifficulty.Medium)]
    [TestCase(PersonaDifficulty.Hard)]
    public async Task Persona_difficulty_survives_a_database_round_trip(PersonaDifficulty difficulty)
    {
        SkipIfPostgresIsNotReachable();
        await using var context = CreateApplicationContext(Guid.NewGuid());
        var service = CreateCompanyService(context);
        var company = await service.CreateCompanyAsync(FirstUserId, new("Клиент"));
        var persona = await service.CreatePersonaAsync(FirstUserId, company.Id,
            new("Олег", "Руководитель", "Сдержанный", difficulty));

        var stored = await ReadScalarAsAdminAsync<string>(
            """SELECT "Difficulty" FROM company."CompanyPersonas" WHERE "Id" = @id;""", persona!.Id);

        stored.Should().Be(difficulty.ToString());
    }

    [Test]
    public async Task AI_never_receives_another_owners_input()
    {
        SkipIfPostgresIsNotReachable();
        await using var context = CreateApplicationContext(OrganizationAId);
        var ai = Substitute.For<AiContracts.ICompanyAi>();
        var service = CreateCompanyService(context, ai);
        foreach (var id in new[] { ColleagueCompanyId, OtherOrganizationCompanyId })
        {
            (await service.GenerateBriefingAsync(FirstUserId, id)).Should().BeNull();
            (await service.GetReadinessAsync(FirstUserId, id)).Should().BeNull();
            (await service.GeneratePersonaAsync(FirstUserId, id, new("Иван", "Закупщик", PersonaDifficulty.Hard)))
                .Should().BeNull();
            (await service.ParseCallLogAsync(FirstUserId, id, new("Заметка"))).Should().BeNull();
        }

        ai.ReceivedCalls().Should().BeEmpty();
    }

    [Test]
    public async Task New_practice_call_during_AI_scoring_prevents_a_stale_cache_write()
    {
        SkipIfPostgresIsNotReachable();
        var organizationId = Guid.NewGuid();
        await using var editing = CreateApplicationContext(organizationId);
        var editor = CreateCompanyService(editing);
        var company = await editor.CreateCompanyAsync(FirstUserId, new("Клиент"));
        await editor.CreatePracticeCallAsync(FirstUserId, company.Id, new("first"));

        await using var reading = CreateApplicationContext(organizationId);
        var ai = Substitute.For<AiContracts.ICompanyAi>();
        ai.GenerateReadinessAsync(Arg.Any<AiContracts.GenerateReadinessRequestDto>(), Arg.Any<CancellationToken>())
            .Returns<Task<AiContracts.ReadinessResultDto?>>(async info =>
            {
                reading.Database.CurrentTransaction.Should().BeNull();
                var request = info.Arg<AiContracts.GenerateReadinessRequestDto>();
                request.SessionIds.Should().Equal("first");
                await editor.CreatePracticeCallAsync(FirstUserId, company.Id, new("second"));
                return new AiContracts.ReadinessResultDto(90, [], [], "Устаревший результат");
            });

        var result = await CreateCompanyService(reading, ai).GetReadinessAsync(FirstUserId, company.Id);

        result!.Score.Should().BeNull();
        (await ReadScalarAsAdminAsync<bool>(
            """SELECT "ReadinessJson" IS NULL AND "ReadinessNoFeedbackUntil" IS NULL FROM company."Companies" WHERE "Id" = @id;""",
            company.Id)).Should().BeTrue();
    }

    [Test]
    public async Task Reminder_lease_is_committed_before_delivery_and_cannot_acknowledge_a_rescheduled_date()
    {
        SkipIfPostgresIsNotReachable();
        var organizationId = Guid.NewGuid();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var deliveries = new List<CompanyFollowUpDueEvent>();
        var handler = new ReminderHandler((envelope, _) =>
        {
            deliveries.Add(envelope.DataAs<CompanyFollowUpDueEvent>()!);
            started.TrySetResult();
            return finish.Task;
        });
        await using var provider = ModuleServices().AddSingleton<LocalEventHandler>(handler).BuildServiceProvider(true);
        await using var sender = TenantScope(provider, organizationId);
        await using var competitor = TenantScope(provider, organizationId);
        var senderDb = sender.ServiceProvider.GetRequiredService<CompanyDbContext>();
        var reminders = sender.ServiceProvider.GetRequiredService<IFollowUpReminderService>();
        var secondPoll = competitor.ServiceProvider.GetRequiredService<IFollowUpReminderService>();
        var editor = competitor.ServiceProvider.GetRequiredService<ICompanyService>();
        var company = await editor.CreateCompanyAsync(FirstUserId, new("Покупатель"));
        var dueAt = DateTime.UtcNow.Date.AddDays(-1);
        await editor.UpdateCompanyFollowUpAsync(FirstUserId, company.Id, new(dueAt, "Старый срок"));

        var pending = reminders.ProcessDueFollowUpsAsync();
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            senderDb.Database.CurrentTransaction.Should().BeNull();
            (await ReadScalarAsAdminAsync<bool>("""
                SELECT "FollowUpClaimId" IS NOT NULL AND "FollowUpClaimUntil" > now() AND "FollowUpNotifiedAt" IS NULL
                FROM company."Companies" WHERE "Id" = @id;
                """, company.Id)).Should().BeTrue();
            (await secondPoll.ProcessDueFollowUpsAsync()).Should().Be(0);
            await editor.UpdateCompanyFollowUpAsync(FirstUserId, company.Id, new(dueAt.AddHours(1), "Новый срок"));
        }
        finally
        {
            finish.TrySetResult();
            await pending;
        }

        (await pending).Should().Be(0);
        (await secondPoll.ProcessDueFollowUpsAsync()).Should().Be(1);
        (await secondPoll.ProcessDueFollowUpsAsync()).Should().Be(0);
        deliveries.Select(item => item.NextActionAt).Should().Equal(dueAt, dueAt.AddHours(1));
        deliveries.Should().OnlyContain(item => item.CompanyId == company.Id && item.UserId == FirstUserId);
    }

    [Test]
    public async Task Notification_failure_leaves_the_schedule_due_for_the_next_worker()
    {
        SkipIfPostgresIsNotReachable();
        var organizationId = Guid.NewGuid();
        var attempts = new List<(Guid? Tenant, Guid CompanyId, DateTime Deadline)>();
        var handler = new ReminderHandler((envelope, services) =>
        {
            var reminder = envelope.DataAs<CompanyFollowUpDueEvent>()!;
            attempts.Add((services.GetRequiredService<ITenantContext>().OrganizationId, reminder.CompanyId, reminder.NextActionAt));
            return attempts.Count == 1
                ? Task.FromException(new InvalidOperationException("Notification unavailable"))
                : Task.CompletedTask;
        });
        await using var provider = ModuleServices().AddSingleton<LocalEventHandler>(handler).BuildServiceProvider(true);
        var dueAt = DateTime.UtcNow.Date.AddDays(-1);
        Guid companyId;
        await using (var first = TenantScope(provider, organizationId))
        {
            var service = first.ServiceProvider.GetRequiredService<ICompanyService>();
            companyId = (await service.CreateCompanyAsync(FirstUserId, new("Покупатель"))).Id;
            await service.UpdateCompanyFollowUpAsync(FirstUserId, companyId, new(dueAt, "Выслать КП"));
            var reminders = first.ServiceProvider.GetRequiredService<IFollowUpReminderService>();
            (await reminders.ProcessDueFollowUpsAsync()).Should().Be(0);
        }

        (await ReadScalarAsAdminAsync<bool>("""
            SELECT "FollowUpClaimId" IS NULL AND "FollowUpClaimUntil" IS NULL AND "FollowUpNotifiedAt" IS NULL
            FROM company."Companies" WHERE "Id" = @id;
            """, companyId)).Should().BeTrue();
        await using var second = TenantScope(provider, organizationId);
        var retry = second.ServiceProvider.GetRequiredService<IFollowUpReminderService>();
        (await retry.ProcessDueFollowUpsAsync()).Should().Be(1);
        (await retry.ProcessDueFollowUpsAsync()).Should().Be(0);
        attempts.Should().Equal((organizationId, companyId, dueAt), (organizationId, companyId, dueAt));
    }

    [Test]
    public async Task System_scan_selects_tenants_and_delivery_uses_the_application_role()
    {
        SkipIfPostgresIsNotReachable();
        var organizations = new Dictionary<Guid, string?>();
        var services = ModuleServices();
        services.AddScoped<IFollowUpReminderService>(scope =>
        {
            var tenant = scope.GetRequiredService<ITenantContext>();
            var database = scope.GetRequiredService<CompanyDbContext>();
            var connection = new NpgsqlConnectionStringBuilder(database.Database.GetConnectionString());
            organizations.Add(tenant.OrganizationId!.Value, connection.Username);
            return Substitute.For<IFollowUpReminderService>();
        });
        await using var provider = services.BuildServiceProvider(true);
        var worker = provider.GetServices<IHostedService>().OfType<FollowUpReminderBackgroundService>().Single();

        await worker.ProcessDueFollowUpsAsync(CancellationToken.None);

        organizations.Should().ContainKey(OrganizationBId);
        organizations.Values.Should().OnlyContain(role => role == LocalCompanyPostgresTestSettings.ApplicationRoleName);
    }

    [Test]
    public async Task Worker_registration_can_be_disabled_without_disabling_CRM()
    {
        await using var provider = ModuleServices(runWorkers: false).BuildServiceProvider(true);
        provider.GetServices<IHostedService>().Should().BeEmpty();
        await using var scope = TenantScope(provider, OrganizationAId);
        scope.ServiceProvider.GetRequiredService<ICompanyService>().Should().NotBeNull();
    }

    private static IServiceCollection ModuleServices(bool runWorkers = true)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = LocalCompanyPostgresTestSettings.ApplicationRoleConnectionString(),
            ["ConnectionStrings:PostgresSystem"] = LocalCompanyPostgresTestSettings.AdminConnectionString(
                LocalCompanyPostgresTestSettings.TestDatabaseName),
            ["FollowUpReminder:PublishMaxAttempts"] = "1"
        }).Build();

        return new ServiceCollection()
            .AddSellevateTenancy()
            .AddSellevateEventing(config)
            .AddSingleton(Substitute.For<AiContracts.ICompanyAi>())
            .AddCompanyModule(config, runWorkers);
    }

    private static AsyncServiceScope TenantScope(IServiceProvider provider, Guid organizationId)
    {
        var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(organizationId);
        return scope;
    }

    private sealed class ReminderHandler(Func<EventEnvelope, IServiceProvider, Task> handle) : LocalEventHandler
    {
        protected override bool AfterCommit => true;
        protected override IReadOnlyCollection<string> Topics => [BuildingBlocks.Eventing.Topics.CompanyFollowUpDue];

        protected override Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices,
            CancellationToken cancellationToken) => handle(envelope, scopedServices);
    }
}
