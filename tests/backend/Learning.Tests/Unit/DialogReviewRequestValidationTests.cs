using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Sellevate.Learning.Features.DialogReviews.Models;

namespace Sellevate.Learning.Tests.Unit;

[TestFixture]
public sealed class DialogReviewRequestValidationTests
{
    [TestCase("session", "Комментарий", true)]
    [TestCase(null, "Комментарий", false)]
    [TestCase("session", " ", false)]
    public void Dispute_requires_both_session_and_comment(string? sessionId, string? comment, bool valid)
    {
        Validate(new CreateScoreDisputeRequestDto(sessionId, null, null, null, comment)).Should().Be(valid);
    }

    [TestCase("upheld", true)]
    [TestCase(null, false)]
    public void Resolution_requires_outcome(string? outcome, bool valid)
    {
        Validate(new ResolveScoreDisputeRequestDto(outcome, null, null)).Should().Be(valid);
    }

    // MVC validates record constructor parameters. DataAnnotations on a generated property
    // are ignored by this binder and can cause a runtime exception instead of a 400 response.
    private static bool Validate(object request)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddControllers();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var context = new ActionContext(new DefaultHttpContext { RequestServices = scope.ServiceProvider },
            new RouteData(), new ActionDescriptor());
        var validator = scope.ServiceProvider.GetRequiredService<IObjectModelValidator>();
        validator.Validate(context, null, string.Empty, request);
        return context.ModelState.IsValid;
    }
}
