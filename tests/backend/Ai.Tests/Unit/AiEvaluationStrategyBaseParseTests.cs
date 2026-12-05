using FluentAssertions;
using NUnit.Framework;
using Sellevate.Ai.Features.Evaluation.Services.Implementation;

namespace Sellevate.Ai.Tests.Unit;

/// <summary>
/// Tests for AiEvaluationStrategyBase.ParseAiResponse — malformed grader JSON paths (AI5).
/// </summary>
[TestFixture]
public class AiEvaluationStrategyBaseParseTests
{
    /// <summary>
    /// <c>ParseAiResponse</c> is <c>protected static</c> on an <c>internal</c> class, and
    /// <c>InternalsVisibleTo</c> is set, so a thin subclass is enough to reach it without making the
    /// method itself more visible than it should be.
    /// </summary>
    private sealed class Exposed : AiEvaluationStrategyBase
    {
        public Exposed() : base(null!, null!, null!, null!) { }

        public static global::Sellevate.Ai.Features.Evaluation.Models.ExerciseEvaluationResult Parse(string json)
            => ParseAiResponse(json);
    }

    [Test]
    public void ParseAiResponse_ValidJson_ReturnsExpected()
    {
        var result = Exposed.Parse("""{"passed": true, "rating": 8, "feedback": "Good"}""");

        result.IsCorrect.Should().BeTrue();
        result.Score.Should().Be(80);
        result.AiFeedback.Should().Be("Good");
    }

    /// <summary>A model that returns the rating as a quoted string still scores.</summary>
    [Test]
    public void ParseAiResponse_RatingAsString_ParsedGracefully()
    {
        var result = Exposed.Parse("""{"passed": false, "rating": "7", "feedback": "ok"}""");

        result.Score.Should().Be(70);
        result.IsCorrect.Should().BeFalse();
    }

    /// <summary>
    /// <c>passed</c> arrives as the string <c>"true"</c>, which parses as the boolean. The result is
    /// correct on the strength of that alone: a rating of 6 would not have reached the
    /// rating-at-least-8 threshold on its own.
    /// </summary>
    [Test]
    public void ParseAiResponse_PassedAsStringTrue_TreatedAsTrue()
    {
        var result = Exposed.Parse("""{"passed": "true", "rating": 6, "feedback": "ok"}""");

        result.IsCorrect.Should().BeTrue();
        result.Score.Should().Be(60);
    }

    [TestCase("not JSON")]
    [TestCase("null")]
    [TestCase("[]")]
    [TestCase("{}")]
    [TestCase("""{"passed":true,"feedback":"Reviewed"}""")]
    [TestCase("""{"passed":true,"rating":{"value":5},"feedback":"Reviewed"}""")]
    [TestCase("""{"passed":true,"rating":"unknown","feedback":"Reviewed"}""")]
    [TestCase("""{"passed":false,"rating":-1,"feedback":"Reviewed"}""")]
    [TestCase("""{"passed":true,"rating":11,"feedback":"Reviewed"}""")]
    [TestCase("""{"passed":true,"rating":5.5,"feedback":"Reviewed"}""")]
    [TestCase("""{"rating":5,"feedback":"Reviewed"}""")]
    [TestCase("""{"passed":"unknown","rating":5,"feedback":"Reviewed"}""")]
    [TestCase("""{"passed":false,"rating":5,"feedback":" "}""")]
    public void ParseAiResponse_UnusableGrade_RaisesProviderFailure(string json)
    {
        var parse = () => Exposed.Parse(json);
        parse.Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void ParseAiResponse_RatingExactly10_NotClamped()
    {
        var result = Exposed.Parse("""{"passed": true, "rating": 10, "feedback": "perfect"}""");

        result.Score.Should().Be(100);
        result.IsCorrect.Should().BeTrue();
    }

    [Test]
    public void ParseAiResponse_RatingExactly1_NotClamped()
    {
        var result = Exposed.Parse("""{"passed": false, "rating": 1, "feedback": "terrible"}""");

        result.Score.Should().Be(10);
        result.IsCorrect.Should().BeFalse();
    }
}
