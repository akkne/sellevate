using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Ai.Common.Constants;
using Sellevate.Ai.Features.Companies;
using Sellevate.Ai.Features.Companies.Services.Abstract;
using Sellevate.BuildingBlocks.Contracts.Ai;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai.Tests.Unit;

internal static class AiTestScope
{
    internal static AiOperation Create(Guid? user = null, bool hasOrganization = true)
    {
        var tenant = new TenantContext();
        if (hasOrganization)
        {
            tenant.SetOrganization(Guid.NewGuid());
        }

        var http = Substitute.For<IHttpContextAccessor>();
        if (user is { } account)
        {
            http.HttpContext.Returns(new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, account.ToString())], "test"))
            });
        }

        return new AiOperation(tenant, http, NullLogger<AiOperation>.Instance);
    }
}

[TestFixture]
internal sealed class CompanyAiTests
{
    private readonly Guid _account = Guid.NewGuid();
    private ICompanyAi _ai = null!;
    private IBriefingService _briefing = null!;
    private IParseLogService _log = null!;
    private IPersonaService _persona = null!;
    private IReadinessService _readiness = null!;

    [SetUp]
    public void SetUp()
    {
        _briefing = Substitute.For<IBriefingService>();
        _log = Substitute.For<IParseLogService>();
        _persona = Substitute.For<IPersonaService>();
        _readiness = Substitute.For<IReadinessService>();
        _ai = new CompanyAi(AiTestScope.Create(_account), _briefing, _log, _persona, _readiness, TimeProvider.System);
    }

    [Test]
    public async Task Briefing_preserves_the_content_and_records_UTC_time()
    {
        var request = new GenerateBriefingRequestDto("Описание компании", "Цель звонка", [], []);
        _briefing.GenerateBriefingAsync(request).Returns("## Кто они\n- Тестовая компания");

        var result = await _ai.GenerateBriefingAsync(request);

        result.Content.Should().Be("## Кто они\n- Тестовая компания");
        result.GeneratedAt.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Test]
    public async Task Parsing_preserves_the_recorded_call_fields()
    {
        var call = new ParsedCallLogDto("Иван Петров", "Обсудили условия", "Взял паузу", new DateTime(2026, 7, 1));
        _log.ParseLogAsync("сырые заметки").Returns(call);

        (await _ai.ParseLogAsync(new ParseCallLogRequestDto("сырые заметки"))).Should().Be(call);
    }

    [TestCase(PersonaDifficulty.Easy)]
    [TestCase(PersonaDifficulty.Medium)]
    [TestCase(PersonaDifficulty.Hard)]
    public async Task Persona_passes_the_typed_difficulty_to_generation(PersonaDifficulty difficulty)
    {
        var request = new GeneratePersonaRequestDto("Описание", "Иван", "Закупщик", difficulty);
        var persona = new GeneratedPersonaDto("Мария Соколова", "Руководитель закупок", "Прагматична.");
        _persona.GeneratePersonaAsync(request).Returns(persona);

        (await _ai.GeneratePersonaAsync(request)).Should().Be(persona);
    }

    [Test]
    public async Task Readiness_preserves_the_score_and_absence_of_feedback()
    {
        var request = new GenerateReadinessRequestDto(_account, "Записать встречу", ["s1", "s2"]);
        var result = new ReadinessResultDto(80, ["Уверенность"], ["Цена"], "Продолжайте практиковаться.");
        _readiness.GenerateReadinessAsync(request).Returns(result, (ReadinessResultDto?)null);

        (await _ai.GenerateReadinessAsync(request)).Should().Be(result);
        (await _ai.GenerateReadinessAsync(request)).Should().BeNull();
    }

    [Test]
    public async Task Readiness_refuses_a_different_account_before_reading_sessions()
    {
        var action = () => _ai.GenerateReadinessAsync(new GenerateReadinessRequestDto(Guid.NewGuid(), null, ["s1"]));
        (await action.Should().ThrowAsync<AiOperationException>()).Which.Failure.Should().Be(AiFailure.AccessDenied);
        await _readiness.DidNotReceiveWithAnyArgs().GenerateReadinessAsync(default!, default);
    }

    [Test]
    public async Task All_input_limits_are_checked_before_metered_work()
    {
        var large = new string('a', AiRequestSizeLimits.MaximumPromptTextCharacters + 1);
        var description = new string('a', AiRequestSizeLimits.MaximumSourceMaterialCharacters - 4);
        var calls = new List<BriefingCallLogDto> { new("я", "я", "я", DateTime.UtcNow) };
        var sessions = Enumerable.Repeat("id", AiRequestSizeLimits.MaximumSessionIdsPerRequest + 1).ToList();
        Func<Task>[] actions =
        [
            () => _ai.GenerateBriefingAsync(new GenerateBriefingRequestDto(description, "я", calls, ["я"])),
            () => _ai.ParseLogAsync(new ParseCallLogRequestDto(large)),
            () => _ai.GeneratePersonaAsync(new GeneratePersonaRequestDto(large, null, null, PersonaDifficulty.Medium)),
            () => _ai.GenerateReadinessAsync(new GenerateReadinessRequestDto(_account, null, sessions)),
        ];

        foreach (var action in actions)
        {
            (await action.Should().ThrowAsync<AiOperationException>()).Which.Failure.Should().Be(AiFailure.InvalidRequest);
        }

        await _briefing.DidNotReceiveWithAnyArgs().GenerateBriefingAsync(default!, default);
        await _log.DidNotReceiveWithAnyArgs().ParseLogAsync(default!, default);
        await _persona.DidNotReceiveWithAnyArgs().GeneratePersonaAsync(default!, default);
        await _readiness.DidNotReceiveWithAnyArgs().GenerateReadinessAsync(default!, default);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Provider_and_configuration_errors_never_expose_the_response(bool networkError)
    {
        const string privateData = "private upstream response";
        Exception error = networkError ? new HttpRequestException(privateData) : new InvalidOperationException(privateData);
        _briefing.GenerateBriefingAsync(Arg.Any<GenerateBriefingRequestDto>()).Returns<string>(_ => throw error);
        _log.ParseLogAsync(Arg.Any<string>()).Returns<ParsedCallLogDto>(_ => throw error);
        _persona.GeneratePersonaAsync(Arg.Any<GeneratePersonaRequestDto>()).Returns<GeneratedPersonaDto>(_ => throw error);
        _readiness.GenerateReadinessAsync(Arg.Any<GenerateReadinessRequestDto>()).Returns<ReadinessResultDto?>(_ => throw error);
        Func<Task>[] actions =
        [
            () => _ai.GenerateBriefingAsync(new GenerateBriefingRequestDto("Описание", null, [], [])),
            () => _ai.ParseLogAsync(new ParseCallLogRequestDto("Заметки")),
            () => _ai.GeneratePersonaAsync(new GeneratePersonaRequestDto("Описание", null, null, PersonaDifficulty.Medium)),
            () => _ai.GenerateReadinessAsync(new GenerateReadinessRequestDto(_account, null, ["s1"])),
        ];

        foreach (var action in actions)
        {
            var failure = (await action.Should().ThrowAsync<AiOperationException>()).Which;
            failure.Failure.Should().Be(AiFailure.Provider);
            failure.ToString().Should().NotContain(privateData);
        }
    }
}
