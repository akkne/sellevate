using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Ai.Infrastructure.Learning;
using Sellevate.BuildingBlocks.Contracts.Learning;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai.Tests.Unit;

[TestFixture]
internal sealed class LearningLookupTests
{
    private static readonly IOptions<AiLearningLookupOptions> OptionsValue = Options.Create(new AiLearningLookupOptions());

    [Test]
    public async Task Cached_skills_are_isolated_by_organization_and_privileges_and_failures_are_not_cached()
    {
        using var cache = new SkillCatalogCache(OptionsValue);
        var tenant = new TenantContext();
        var queries = Substitute.For<ILearningQueries>();
        var lookup = new SkillLookupClient(queries, OptionsValue, cache, tenant, NullLogger<SkillLookupClient>.Instance);
        var id = Guid.NewGuid();
        Task<IReadOnlyList<SkillInfo>> Catalog(string name) =>
            Task.FromResult<IReadOnlyList<SkillInfo>>([new SkillInfo(id, "calls", name)]);
        queries.GetSkillsAsync(Arg.Any<CancellationToken>()).Returns(
            Task.FromException<IReadOnlyList<SkillInfo>>(new TimeoutException()),
            Catalog("Глобальный"), Catalog("Организация"), Catalog("Платформа"));

        (await lookup.GetSkillSummariesAsync()).Should().BeEmpty();
        (await lookup.GetSkillSummariesAsync())[id].Title.Should().Be("Глобальный");
        tenant.SetOrganization(Guid.NewGuid());
        (await lookup.GetSkillSummariesAsync())[id].Title.Should().Be("Организация");
        (await lookup.GetSkillSummariesAsync())[id].Title.Should().Be("Организация");
        tenant.EnterPlatformMode();
        (await lookup.GetSkillSummariesAsync())[id].Title.Should().Be("Платформа");
        await queries.Received(4).GetSkillsAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Assignment_requires_an_organization_and_distinguishes_timeout_from_caller_cancellation()
    {
        var tenant = new TenantContext();
        var queries = Substitute.For<ILearningQueries>();
        var lookup = new AssignmentPracticeContextClient(queries, tenant, OptionsValue,
            NullLogger<AssignmentPracticeContextClient>.Instance);
        var user = Guid.NewGuid();
        var info = new AssignmentPracticeInfo(Guid.NewGuid(), "Задание", "Цель", "Иван", "Закупщик", null, "Medium");
        queries.GetPracticeContextAsync(user, "mode", Arg.Any<CancellationToken>()).Returns(
            Task.FromException<AssignmentPracticeInfo?>(new OperationCanceledException()),
            Task.FromResult<AssignmentPracticeInfo?>(info));

        (await lookup.GetPracticeContextAsync(user, "mode")).Should().BeNull();
        await queries.DidNotReceiveWithAnyArgs().GetPracticeContextAsync(default, default!, default);
        tenant.SetOrganization(Guid.NewGuid());
        (await lookup.GetPracticeContextAsync(user, "mode")).Should().BeNull();
        var assignment = await lookup.GetPracticeContextAsync(user, "mode");
        assignment!.AssignmentId.Should().Be(info.AssignmentId);
        assignment.PersonaName.Should().Be(info.PersonaName);
        var cancelled = () => lookup.GetPracticeContextAsync(user, "mode", new CancellationToken(true));
        await cancelled.Should().ThrowAsync<OperationCanceledException>();
    }
}
