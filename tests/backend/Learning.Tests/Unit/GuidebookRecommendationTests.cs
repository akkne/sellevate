using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Learning.Features.Techniques;
using Sellevate.Learning.Features.Techniques.Models;
using Sellevate.Learning.Infrastructure.Ai;
using Sellevate.Learning.Infrastructure.Data;

namespace Sellevate.Learning.Tests.Unit;

[TestFixture]
public sealed class GuidebookRecommendationTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _otherOrganization = Guid.NewGuid();
    private readonly Guid _cardId = Guid.NewGuid();
    private ServiceProvider _services = null!;
    private IOpenAiChatService _text = null!;

    [SetUp]
    public async Task SetUp()
    {
        var databaseName = Guid.NewGuid().ToString();
        _text = Substitute.For<IOpenAiChatService>();
        var services = new ServiceCollection();
        services.AddSellevateTenancy().AddTechniqueFeatureServices();
        services.AddSingleton(_text);
        services.AddDbContext<LearningDbContext>((provider, options) => options.UseInMemoryDatabase(databaseName)
            .AddInterceptors(provider.GetRequiredService<TenantSaveChangesInterceptor>()));
        _services = services.BuildServiceProvider();
        using var scope = _services.CreateScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(_otherOrganization);
        var database = scope.ServiceProvider.GetRequiredService<LearningDbContext>();
        database.Techniques.AddRange(new Technique { Id = _cardId, Name = "Pause", Slug = "pause" },
            new Technique { Id = Guid.NewGuid(), Name = "Private sales script", Slug = "private", OrganizationId = _otherOrganization });
        await database.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _services.Dispose();

    [TestCase(true)]
    [TestCase(false)]
    public async Task LearnerReadPersistsInPersonalOrSelectedWorkspace(bool personal)
    {
        var organizationId = personal ? _userId : Guid.NewGuid();
        using var request = _services.CreateScope();
        var requestTenant = request.ServiceProvider.GetRequiredService<TenantContext>();
        requestTenant.EnterPlatformMode();
        if (!personal)
        {
            requestTenant.SetOrganization(organizationId);
        }

        var workspace = request.ServiceProvider.GetRequiredService<GuidebookWorkspace>();
        workspace.SelectLearner(_userId);
        await workspace.Library.MarkTechniqueSeenAsync("pause", _userId);
        await workspace.Library.MarkTechniqueSeenAsync("pause", _userId);
        var article = await workspace.Library.GetTechniqueBySlugAsync("pause", _userId);
        article!.Card.IsNew.Should().BeFalse();
        (await workspace.Library.GetTechniqueBySlugAsync("private", _userId)).Should().BeNull();

        using var read = _services.CreateScope();
        read.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(organizationId);
        var progress = await read.ServiceProvider.GetRequiredService<LearningDbContext>().UserTechniqueProgressRecords.SingleAsync();
        progress.OrganizationId.Should().Be(organizationId);
        progress.UserId.Should().Be(_userId);
        progress.TechniqueId.Should().Be(_cardId);
    }

    [Test]
    public async Task RecommendationUsesOnlyVisibleCatalogAndMatchesTheReturnedIndex()
    {
        using var request = _services.CreateScope();
        request.ServiceProvider.GetRequiredService<TenantContext>().EnterPlatformMode();
        var workspace = request.ServiceProvider.GetRequiredService<GuidebookWorkspace>();
        workspace.SelectLearner(_userId);
        var goal = new TechniqueRecommendationRequest("I keep interrupting", "en");
        _text.GenerateTextAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("""{"index":1,"reason":"Let the customer finish."}""");

        var match = await workspace.Recommendations.RecommendAsync(_userId, goal, default);
        match.Technique!.Id.Should().Be(_cardId);
        match.Reason.Should().Be("Let the customer finish.");
        await _text.Received(1).GenerateTextAsync(Arg.Any<string>(),
            Arg.Is<string>(input => input.Contains(goal.Goal) && input.Contains("Pause") && !input.Contains("Private sales script")), default);

        _text.GenerateTextAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("""{"index":2,"reason":"Invented"}""");
        await FluentActions.Awaiting(() => workspace.Recommendations.RecommendAsync(_userId, goal, default))
            .Should().ThrowAsync<JsonException>();

        _text.ClearReceivedCalls();
        var none = await workspace.Recommendations.RecommendAsync(_userId, goal with { TeamOnly = true }, default);
        none.Technique.Should().BeNull();
        await _text.DidNotReceiveWithAnyArgs().GenerateTextAsync(default!, default!, default);
    }
}
