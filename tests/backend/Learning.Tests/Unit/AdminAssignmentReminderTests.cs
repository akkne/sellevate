using System.Reflection;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Primitives;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Learning.Common.Constants;
using Sellevate.Learning.Features.Admin;
using Sellevate.Learning.Features.Assignments.Models;
using Sellevate.Learning.Features.Assignments.Services.Abstract;

namespace Sellevate.Learning.Tests.Unit;

[TestFixture]
public sealed class AdminAssignmentReminderTests
{
    private const string Header = "Idempotency-Key";
    private const string Key = "d1f31926-f702-4fcc-96aa-089fbcc4b739";

    [Test]
    public void Remind_RequiresAnOrganizationAdministrator()
    {
        var controller = typeof(AdminAssignmentsController);
        controller.GetCustomAttribute<TenantScopedAttribute>().Should().NotBeNull();
        controller.GetCustomAttribute<AuthorizeAttribute>()!.Policy.Should().Be(AuthorizationPolicies.RequireOrganizationAdministrator);
        controller.GetMethod(nameof(AdminAssignmentsController.Remind))!
            .GetCustomAttribute<AllowAnonymousAttribute>().Should().BeNull();
    }

    [Test]
    public async Task Remind_WithoutOrganizationOrActor_DoesNotStartDelivery()
    {
        var assignments = Substitute.For<IAssignmentService>();
        var platform = new TenantContext();
        platform.EnterPlatformMode();
        var noOrganization = Create(assignments, Guid.NewGuid(), platform);
        (await noOrganization.Remind(Guid.NewGuid())).Result.Should().BeOfType<ForbidResult>();

        foreach (var actor in new Guid?[] { null, Guid.Empty })
        {
            var noActor = Create(assignments, actor);
            (await noActor.Remind(Guid.NewGuid())).Result.Should().BeOfType<UnauthorizedResult>();
        }

        assignments.ReceivedCalls().Should().BeEmpty();
    }

    [TestCase("", null)]
    [TestCase("  ", null)]
    [TestCase("bad-key", "bad-key")]
    [TestCase("00000000-0000-0000-0000-000000000000", null)]
    [TestCase(Key + "," + Key, Key)]
    [TestCase(Key, Key, Key)]
    [TestCase(Key, Key, "")]
    public async Task Remind_InvalidOrRepeatedHeader_IsRejectedBeforeDelivery(
        string first, string? bound, string? second = null)
    {
        var assignments = Substitute.For<IAssignmentService>();
        var controller = Create(assignments, Guid.NewGuid());
        controller.Request.Headers[Header] = second is null ? first : new StringValues([first, second]);

        var response = await controller.Remind(Guid.NewGuid(), idempotencyKey: bound);

        response.Result.Should().BeOfType<BadRequestObjectResult>().Which.Value.Should()
            .BeEquivalentTo(new { message = "Укажите в заголовке Idempotency-Key один ненулевой UUID." });
        assignments.ReceivedCalls().Should().BeEmpty();
    }

    [Test]
    public async Task Remind_WithoutHeader_GeneratesANewKeyForEachRequest()
    {
        var actor = Guid.NewGuid();
        var assignment = Guid.NewGuid();
        var assignments = Substitute.For<IAssignmentService>();
        var keys = new List<Guid>();
        var result = new AssignmentReminderResultDto(1, AssignmentReminderScopes.Unfinished);
        assignments.RemindAsync(assignment, actor, Arg.Do<Guid>(keys.Add)).Returns(result);

        for (var i = 0; i < 2; i++)
        {
            var response = await Create(assignments, actor).Remind(assignment);
            response.Result.Should().BeOfType<OkObjectResult>().Which.Value.Should().Be(result);
        }

        keys.Should().HaveCount(2).And.OnlyHaveUniqueItems().And.NotContain(Guid.Empty);
    }

    [TestCase(null)]
    [TestCase(Key)]
    public async Task Remind_ValidHeader_ForwardsRequestIdentityAudienceAndCancellation(string? bound)
    {
        var actor = Guid.NewGuid();
        var assignment = Guid.NewGuid();
        var assignments = Substitute.For<IAssignmentService>();
        var controller = Create(assignments, actor);
        controller.Request.Headers[Header] = Key;
        using var lifetime = new CancellationTokenSource();
        var scope = AssignmentReminderScopes.NotStarted;
        var result = new AssignmentReminderResultDto(2, scope);
        assignments.RemindAsync(assignment, actor, Guid.Parse(Key), scope, lifetime.Token).Returns(result);

        var response = await controller.Remind(assignment, scope, bound, lifetime.Token);

        response.Result.Should().BeOfType<OkObjectResult>().Which.Value.Should().Be(result);
        assignments.ReceivedCalls().Should().ContainSingle();
    }

    private static AdminAssignmentsController Create(IAssignmentService assignments, Guid? actor, TenantContext? tenant = null)
    {
        if (tenant is null)
        {
            tenant = new TenantContext();
            tenant.SetOrganization(Guid.NewGuid());
        }

        var context = new DefaultHttpContext();
        if (actor.HasValue)
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", actor.Value.ToString())], "Test"));
        }

        return new AdminAssignmentsController(assignments, Substitute.For<IAssignmentDashboardService>(),
            tenant, NullLogger<AdminAssignmentsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
        };
    }
}
