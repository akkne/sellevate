using FluentAssertions;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Gamification.Eventing;

namespace Sellevate.Gamification.Tests.Unit;

[TestFixture]
public sealed class GamificationPublisherTests
{
    [Test]
    public async Task Publisher_ForwardsEachPayloadToItsLocalHandlerBeforeSave()
    {
        var events = Substitute.For<IModuleEvents>();
        var publisher = new GamificationEventPublisher(events);
        var user = Guid.NewGuid();
        var grant = new ExperiencePointsGrantedEvent(user, 40, "exercise");
        var unlock = new AchievementUnlockedEvent(user, "first_lesson", "Первый шаг");
        var milestone = new StreakMilestoneEvent(user, 7, 50);
        var weights = new GamificationDialogWeightsUpdatedEvent(30, 30, 20, 20, 1.1);

        await publisher.PublishExperiencePointsGrantedAsync(grant);
        await publisher.PublishAchievementUnlockedAsync(unlock);
        await publisher.PublishStreakMilestoneAsync(milestone);
        await publisher.PublishDialogWeightsUpdatedAsync(weights);

        Received.InOrder(() =>
        {
            events.Raise(Topics.XpGranted, grant);
            events.Raise(Topics.AchievementUnlocked, unlock);
            events.Raise(Topics.StreakMilestone, milestone);
            events.Raise(Topics.GamificationDialogWeightsUpdated, weights);
        });
    }

    [Test]
    public async Task Publisher_RefusesCancelledOperations()
    {
        var events = Substitute.For<IModuleEvents>();
        var publisher = new GamificationEventPublisher(events);
        var grant = new ExperiencePointsGrantedEvent(Guid.NewGuid(), 40, "exercise");

        Func<Task> cancelled = () => publisher.PublishExperiencePointsGrantedAsync(grant, new CancellationToken(true));
        await cancelled.Should().ThrowAsync<OperationCanceledException>();
        events.ReceivedCalls().Should().BeEmpty();
    }
}
