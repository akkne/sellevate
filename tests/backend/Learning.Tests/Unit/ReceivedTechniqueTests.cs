using System.Text.Json;
using FluentAssertions;
using NUnit.Framework;
using Sellevate.Learning.Common.Constants;
using Sellevate.Learning.Features.Assignments.Models;
using Sellevate.Learning.Features.Lessons.Models;
using Sellevate.Learning.Features.Programs.Models;
using Sellevate.Learning.Features.Reference.Models;
using Sellevate.Learning.Features.SkillTree.Models;
using Sellevate.Learning.Features.Techniques.Services.Implementation;
using Sellevate.Learning.Infrastructure.Data;

namespace Sellevate.Learning.Tests.Unit;

[TestFixture]
public sealed class ReceivedTechniqueTests
{
    private static LessonVersion AddLesson(LearningDbContext database, Guid skillId)
    {
        var organizationId = LearningDbContextFactory.DefaultOrganizationId;
        var topic = new Topic { Id = Guid.NewGuid(), SkillId = skillId, OrganizationId = organizationId };
        var lesson = new Lesson { Id = Guid.NewGuid(), TopicId = topic.Id, OrganizationId = organizationId, IsArchived = true };
        var version = new LessonVersion
        {
            Id = Guid.NewGuid(),
            LessonId = lesson.Id,
            OrganizationId = organizationId,
            Status = LessonVersionStatuses.Published,
            Content = JsonSerializer.Serialize(new
            {
                title = "Телефонный разговор",
                exercises = new object[]
                {
                    new
                    {
                        type = "free_text", exerciseId = Guid.NewGuid(),
                        content = new { ai_prompt = "SECRET", guidebook = new { title = "Сверка", summary = "Перед расчётом", body = "Уточни, кто делает замер." } }
                    },
                    new { type = "theory_card", exerciseId = Guid.NewGuid(), content = new { title = "Сроки", layout = "bullets", items = new[] { "Дата замера", "Дата расчёта" } } },
                    new { type = "choose_option", exerciseId = Guid.NewGuid(), content = new { explanation = "SECRET", options = new[] { new { is_correct = true, text = "SECRET" } } } }
                }
            })
        };
        database.Topics.Add(topic);
        database.Lessons.Add(lesson);
        database.LessonVersions.Add(version);
        return version;
    }

    private static Assignment Issue(LearningDbContext database, Guid userId, string kind, Guid reference)
    {
        var assignment = new Assignment
        {
            Id = Guid.NewGuid(),
            Title = "Домашняя работа",
            Status = AssignmentStatuses.Active,
            Content = JsonSerializer.Serialize(new { items = new[] { new { kind, reference, orderIndex = 0 } } })
        };
        database.Assignments.Add(assignment);
        database.AssignmentProgressRecords.Add(new AssignmentProgress
        {
            Id = Guid.NewGuid(),
            AssignmentId = assignment.Id,
            UserId = userId,
            Status = AssignmentProgressStatuses.Completed,
        });
        return assignment;
    }

    [Test]
    public async Task IssuedHomework_SearchDetailCountsAndSeenArePersonalAndKeepTheFrozenText()
    {
        var databaseName = Guid.NewGuid().ToString();
        await using var database = LearningDbContextFactory.CreateInMemory(databaseName);
        var user = Guid.NewGuid();
        var colleague = Guid.NewGuid();
        var skill = new Skill { Id = Guid.NewGuid(), Title = "Продажи", IconicName = "sales" };
        database.Skills.Add(skill);
        var version = AddLesson(database, skill.Id);
        Issue(database, user, AssignmentContentItemKinds.LessonVersion, version.Id).Status = AssignmentStatuses.Closed;
        Issue(database, user, AssignmentContentItemKinds.LessonVersion, version.Id);
        Issue(database, colleague, AssignmentContentItemKinds.LessonVersion, version.Id).OpensAt = DateTime.UtcNow.AddDays(1);
        await database.SaveChangesAsync();

        var service = new TechniqueService(database);
        var cards = await service.GetTechniqueCardsAsync(user, "sales", null, []);
        cards.Select(card => card.Name).Should().BeEquivalentTo(["Сверка", "Сроки"]);
        var card = (await service.GetTechniqueCardsAsync(user, null, "замер", [])).Single(row => row.Name == "Сверка");
        card.TeamSource.Should().Be("Телефонный разговор");
        (await service.GetTechniqueBySlugAsync(card.Slug, user))!.Body.Should().Be("Уточни, кто делает замер.");
        (await service.GetTechniqueCardsAsync(user, null, "SECRET", [])).Should().BeEmpty();

        await service.MarkTechniqueSeenAsync(card.Slug, user);
        await service.MarkTechniqueSeenAsync(card.Slug, user);
        var meta = await service.GetTechniqueMetaAsync(user);
        meta.TotalCount.Should().Be(2);
        meta.UserCounts.Unseen.Should().Be(1);
        meta.Skills.Single().TechniqueCount.Should().Be(2);

        (await service.GetTechniqueMetaAsync(colleague)).TotalCount.Should().Be(0);
        (await service.GetTechniqueBySlugAsync(card.Slug, colleague)).Should().BeNull();
        await service.MarkTechniqueSeenAsync(card.Slug, colleague);
        database.UserTechniqueProgressRecords.Count().Should().Be(1);
        await using var otherDatabase = LearningDbContextFactory.CreateInMemory(databaseName, Guid.NewGuid());
        (await new TechniqueService(otherDatabase).GetTechniqueBySlugAsync(card.Slug, user)).Should().BeNull();
    }

    [Test]
    public async Task PreviousProgrammePinsAndAssignedReferenceOverridesRemainReadable()
    {
        await using var database = LearningDbContextFactory.CreateInMemory();
        var user = Guid.NewGuid();
        var skillId = Guid.NewGuid();
        var lessonVersion = AddLesson(database, skillId);
        var program = new ProgramVersion { Id = Guid.NewGuid(), Status = ProgramVersionStatuses.Archived };
        database.ProgramVersions.Add(program);
        database.ProgramItems.Add(new ProgramItem { Id = Guid.NewGuid(), ProgramVersionId = program.Id, LessonVersionId = lessonVersion.Id, LessonId = lessonVersion.LessonId, SkillId = skillId });
        database.ProgramEnrollments.Add(new ProgramEnrollment { Id = Guid.NewGuid(), UserId = user, ProgramVersionId = Guid.NewGuid(), GuidebookProgramVersionIds = [program.Id] });
        var material = new ReferenceMaterial { Id = Guid.NewGuid(), SkillId = skillId, Title = "Расчёт", MarkdownContent = "Общий текст" };
        var local = new ReferenceMaterial
        {
            Id = Guid.NewGuid(),
            ParentMaterialId = material.Id,
            OrganizationId = LearningDbContextFactory.DefaultOrganizationId,
            SkillId = skillId,
            Title = "Условия расчёта",
            MarkdownContent = "Проверь условия доставки.",
            Tags = "доставка,цена"
        };
        database.ReferenceMaterials.AddRange(material, local);
        Issue(database, user, AssignmentContentItemKinds.ReferenceMaterial, material.Id);
        await database.SaveChangesAsync();

        var service = new TechniqueService(database);
        var received = await service.GetTechniqueCardsAsync(user, null, null, []);
        received.Should().HaveCount(3);
        var reference = (await service.GetTechniqueCardsAsync(user, null, null, ["доставка"])).Single();
        (await service.GetTechniqueBySlugAsync(reference.Slug, user))!.Body.Should().Be(local.MarkdownContent);
        (await service.GetTechniqueBySlugAsync(reference.Slug, Guid.NewGuid())).Should().BeNull();
    }
}
