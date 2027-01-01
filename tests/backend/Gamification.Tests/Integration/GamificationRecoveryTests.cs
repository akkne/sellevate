using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Contracts.Gamification;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Gamification.Common.Constants;
using Sellevate.Gamification.Eventing;
using Sellevate.Gamification.Features.Achievements.Models;
using Sellevate.Gamification.Features.Gamification.Models;

namespace Sellevate.Gamification.Tests.Integration;

[TestFixture]
[Category("Integration")]
public sealed class GamificationRecoveryTests : GamificationPostgresFixture
{
    [Test]
    public async Task Reconciliation_RefusesUserScopesAndUnboundedWindows()
    {
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        var now = DateTime.UtcNow;
        var start = now.AddDays(-1);
        var recovery = scope.ServiceProvider.GetRequiredService<IGamificationRecovery>();
        Func<Task> userCall = () => recovery.ReadAsync(start, now);
        await userCall.Should().ThrowAsync<UnauthorizedAccessException>();

        await using var system = provider.CreateAsyncScope();
        system.ServiceProvider.GetRequiredService<TenantContext>().EnterSystemMode();
        var authorized = system.ServiceProvider.GetRequiredService<IGamificationRecovery>();
        Func<Task> wide = () => authorized.ReadAsync(start.AddTicks(-1), now);
        await wide.Should().ThrowAsync<ArgumentOutOfRangeException>();
        Func<Task> large = () => authorized.ReadAsync(start, now, take: 501);
        await large.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Reconciliation_PagesNewAwards_ExcludesUnlinkedHistoricalRows_AndDoesNotMutateBalances()
    {
        await using var provider = CreateProvider();
        var organization = Guid.NewGuid();
        var user = Guid.NewGuid();
        var importedUser = Guid.NewGuid();
        var from = DateTime.UtcNow.AddMinutes(-1);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        await WithTenantAsync(provider, organization, async database =>
        {
            var achievement = new Achievement
            {
                Id = Guid.NewGuid(),
                Key = "first_lesson",
                Title = "Первый шаг",
                ConditionType = AchievementConditionTypes.FirstLesson,
            };
            database.Achievements.Add(achievement);
            database.UserAchievements.Add(new UserAchievement
            {
                Id = Guid.NewGuid(),
                UserId = importedUser,
                AchievementId = achievement.Id,
                UnlockedAt = DateTime.UtcNow,
            });
            database.UserExperiencePointsRecords.Add(new UserExperiencePointsRecord
            {
                Id = Guid.NewGuid(),
                UserId = importedUser,
                SourceEventId = Guid.NewGuid(),
                Amount = 123,
                EarnedAt = DateTime.UtcNow,
                Source = "legacy",
            });
            database.UserStreaks.Add(new UserStreak
            {
                Id = Guid.NewGuid(),
                UserId = user,
                CurrentStreakDayCount = 6,
                LongestStreakDayCount = 6,
                LastActivityDate = today.AddDays(-1),
            });
            await database.SaveChangesAsync();
        });

        var lesson = new LessonCompletedEvent(user, Guid.NewGuid(), 100);
        var skill = new SkillCompletedEvent(user, Guid.NewGuid());
        var exercise = new ExerciseCompletedEvent(user, "choose_option", 100, true, Guid.NewGuid());
        await Task.WhenAll(
            PublishAsync(provider, organization, Topics.LessonCompleted, lesson),
            PublishAsync(provider, organization, Topics.LessonCompleted, lesson),
            PublishAsync(provider, organization, Topics.ExerciseCompleted, exercise),
            PublishAsync(provider, organization, Topics.ExerciseCompleted, exercise));
        await PublishAsync(provider, organization, Topics.SkillCompleted, skill);
        await PublishAsync(provider, organization, Topics.SkillCompleted, skill);

        var until = DateTime.UtcNow.AddMinutes(1);
        await using var system = provider.CreateAsyncScope();
        system.ServiceProvider.GetRequiredService<TenantContext>().EnterSystemMode();
        var recovery = system.ServiceProvider.GetRequiredService<IGamificationRecovery>();
        var first = await recovery.ReadAsync(from, until, take: 1);
        first.Next.Should().NotBeNull();
        var second = await recovery.ReadAsync(from, until, first.Next, 1);
        second.Next.Should().NotBeNull();
        var third = await recovery.ReadAsync(from, until, second.Next, 1);
        third.Next.Should().BeNull();

        var pages = new[] { first, second, third };
        var awards = await recovery.ReadAsync(from, until);
        awards.Achievements.Should().BeEquivalentTo(pages.SelectMany(page => page.Achievements));
        awards.Grants.Should().BeEquivalentTo(pages.SelectMany(page => page.Grants));
        awards.Milestones.Should().BeEquivalentTo(pages.SelectMany(page => page.Milestones));
        awards.Grants.Should().HaveCount(2).And.OnlyContain(grant => grant.UserId == user);
        awards.Grants.Sum(grant => grant.Amount).Should().Be(60);
        var milestone = awards.Milestones.Should().ContainSingle().Which;
        milestone.DayCount.Should().Be(7);
        milestone.AchievedOn.Should().Be(today);
        milestone.BonusXp.Should().Be(50);
        awards.Achievements.Should().ContainSingle().Which.UserId.Should().Be(user);

        await WithTenantAsync(provider, organization, async database =>
        {
            (await database.CompletedActivities.CountAsync()).Should().Be(3);
            var progress = await database.UserLearningProgressRecords.SingleAsync();
            progress.CompletedLessonCount.Should().Be(1);
            progress.HasCompletedAnySkill.Should().BeTrue();
            (await database.UserExperiencePointsRecords.SumAsync(grant => grant.Amount)).Should().Be(183);
            (await database.UserAchievements.CountAsync()).Should().Be(2);
            var achievement = await database.UserAchievements.SingleAsync(record => record.UserId == user);
            awards.Achievements.Single().UserAchievementId.Should().Be(achievement.Id);
            var grantIds = await database.UserExperiencePointsRecords.Where(record => record.UserId == user)
                .Select(grant => grant.Id).ToListAsync();
            awards.Grants.Select(grant => grant.GrantId).Should().BeEquivalentTo(grantIds);
        });
    }
}
