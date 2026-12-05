using FluentAssertions;
using NUnit.Framework;
using Sellevate.Learning.Common.Constants;
using Sellevate.Learning.Features.Assignments.Models;
using Sellevate.Learning.Features.Assignments.Services.Implementation;

namespace Sellevate.Learning.Tests.Unit;

[TestFixture]
public sealed class MyAssignmentSummaryTests
{
    [TestCase(AssignmentStatuses.Closed, AssignmentProgressStatuses.InProgress)]
    [TestCase(AssignmentStatuses.Active, AssignmentProgressStatuses.Completed)]
    public async Task A_past_assignment_is_visible_only_to_its_recipient_in_the_issuing_organization(string status, string progressStatus)
    {
        var databaseName = Guid.NewGuid().ToString();
        await using var db = LearningDbContextFactory.CreateInMemory(databaseName);
        var id = Guid.NewGuid();
        var user = Guid.NewGuid();
        db.Assignments.Add(new Assignment { Id = id, Title = "Opening the call", Status = status });
        db.AssignmentProgressRecords.Add(new AssignmentProgress
        {
            Id = Guid.NewGuid(),
            AssignmentId = id,
            UserId = user,
            Status = progressStatus,
            AttemptCount = 2,
            BestScore = 90,
        });
        await db.SaveChangesAsync();

        var service = new MyAssignmentService(db);
        (await service.GetActiveForUserAsync(user)).Should().BeEmpty();
        (await service.GetSummaryForUserAsync(user, id)).Should().Be(
            new MyAssignmentSummaryDto("Opening the call", null, status, progressStatus, null, 2, 90));
        (await service.GetSummaryForUserAsync(Guid.NewGuid(), id)).Should().BeNull();

        await using var otherOrganization = LearningDbContextFactory.CreateInMemory(databaseName, Guid.NewGuid());
        (await new MyAssignmentService(otherOrganization).GetSummaryForUserAsync(user, id)).Should().BeNull();
    }
}
