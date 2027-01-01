using FluentAssertions;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Eventing;

namespace Sellevate.BuildingBlocks.Tests;

/// <summary>Checks the reflected module event catalogue.</summary>
[TestFixture]
public sealed class TopicsCatalogTests
{
    [Test]
    public void All_ContainsEveryDeclaredBaseTopic()
    {
        Topics.All.Should().Contain(new[]
        {
            Topics.UserRegistered,
            Topics.FriendRequestReceived,
            Topics.FriendRequestAccepted,
            Topics.ChatMessageSent,
            Topics.ChatMessageRead,
            Topics.DiscussReplyCreated,
            Topics.AchievementUnlocked,
            Topics.StreakMilestone,
            Topics.CompanyFollowUpDue,
            Topics.OrganizationCreated,
            Topics.OrganizationUpdated,
            Topics.OrganizationSuspended,
        });
    }

    [Test]
    public void All_AreDomainEventNames()
    {
        Topics.All.Should().OnlyContain(topic => !topic.StartsWith('.'));
    }

    [Test]
    public void All_HasNoDuplicates()
    {
        Topics.All.Should().OnlyHaveUniqueItems();
    }
}
