using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Company.Common.Constants;
using Sellevate.Company.Features.Companies.Endpoints;
using Sellevate.Company.Features.Companies.Exceptions;
using Sellevate.Company.Features.Companies.Models;
using Sellevate.Company.Features.Companies.Services.Abstract;
using AiContracts = Sellevate.BuildingBlocks.Contracts.Ai;

namespace Sellevate.Company.Tests.Unit;

[TestFixture]
public sealed class CompanyControllerTests
{
    private static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid CompanyId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private ICompanyService _companyService = null!;
    private CompanyController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _companyService = Substitute.For<ICompanyService>();
        _controller = new CompanyController(_companyService)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, UserId.ToString())],
                        "TestAuth"))
                }
            }
        };
    }

    private static CreateCallLogEntryRequestDto CreateLogRequest(Guid? contactId = null) =>
        new("Иван", "pitch", "ok", DateTime.UtcNow, contactId);

    private static UpdateCallLogEntryRequestDto UpdateLogRequest(Guid? contactId = null) =>
        new("Иван", "pitch", "ok", DateTime.UtcNow, contactId);

    [Test]
    public async Task GenerateBriefing_returns_503_when_provider_fails()
    {
        var companyId = Guid.NewGuid();
        _companyService
            .GenerateBriefingAsync(UserId, companyId, Arg.Any<CancellationToken>())
            .Returns<CompanyBriefingDto?>(
                _ => throw new AiContracts.AiOperationException(AiContracts.AiFailure.Provider));

        var result = await _controller.GenerateBriefing(companyId, CancellationToken.None);

        var objectResult = result.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(503);
    }

    [Test]
    public async Task GetReadiness_returns_503_when_provider_fails()
    {
        var companyId = Guid.NewGuid();
        _companyService
            .GetReadinessAsync(UserId, companyId, Arg.Any<CancellationToken>())
            .Returns<CompanyReadinessDto?>(
                _ => throw new AiContracts.AiOperationException(AiContracts.AiFailure.Provider));

        var result = await _controller.GetReadiness(companyId, CancellationToken.None);

        var objectResult = result.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(503);
    }

    [Test]
    public async Task GenerateBriefing_reports_quota_exhaustion_without_provider_details()
    {
        _companyService
            .GenerateBriefingAsync(UserId, CompanyId, Arg.Any<CancellationToken>())
            .Returns<CompanyBriefingDto?>(_ => throw new AiContracts.AiOperationException(AiContracts.AiFailure.QuotaExceeded));

        var result = await _controller.GenerateBriefing(CompanyId, CancellationToken.None);

        var response = result.Should().BeOfType<ObjectResult>().Subject;
        response.StatusCode.Should().Be(503);
        response.Value.Should().BeEquivalentTo(new { message = CompanyErrorMessages.AiQuotaReached });
    }

    [Test]
    public async Task GetReadiness_returns_forbidden_when_AI_rejects_the_caller()
    {
        _companyService
            .GetReadinessAsync(UserId, CompanyId, Arg.Any<CancellationToken>())
            .Returns<CompanyReadinessDto?>(_ => throw new AiContracts.AiOperationException(AiContracts.AiFailure.AccessDenied));

        var result = await _controller.GetReadiness(CompanyId, CancellationToken.None);

        result.Should().BeOfType<ForbidResult>();
    }

    [Test]
    public async Task CreateCallLogEntry_ReturnsBadRequest_OnContactNotFoundInCompanyException()
    {
        var contactId = Guid.NewGuid();
        _companyService
            .CreateCallLogEntryAsync(UserId, CompanyId, Arg.Any<CreateCallLogEntryRequestDto>(), Arg.Any<CancellationToken>())
            .Returns<CallLogEntryDto?>(_ => throw new ContactNotFoundInCompanyException(contactId, CompanyId));

        var result = await _controller.CreateCallLogEntry(CompanyId, CreateLogRequest(contactId), CancellationToken.None);

        var badRequest = result.Result.Should().BeOfType<BadRequestObjectResult>().Subject;
        badRequest.Value.Should().BeEquivalentTo(new { code = "CONTACT_NOT_FOUND", message = "Указанный контакт не найден в этой компании." });
    }

    [Test]
    public async Task UpdateCallLogEntry_ReturnsBadRequest_OnContactNotFoundInCompanyException()
    {
        var contactId = Guid.NewGuid();
        var logId = Guid.NewGuid();
        _companyService
            .UpdateCallLogEntryAsync(UserId, CompanyId, logId, Arg.Any<UpdateCallLogEntryRequestDto>(), Arg.Any<CancellationToken>())
            .Returns<CallLogEntryDto?>(_ => throw new ContactNotFoundInCompanyException(contactId, CompanyId));

        var result = await _controller.UpdateCallLogEntry(CompanyId, logId, UpdateLogRequest(contactId), CancellationToken.None);

        var badRequest = result.Result.Should().BeOfType<BadRequestObjectResult>().Subject;
        badRequest.Value.Should().BeEquivalentTo(new { code = "CONTACT_NOT_FOUND", message = "Указанный контакт не найден в этой компании." });
    }

    [Test]
    public async Task CreateCallLogEntry_ReturnsCreated_WhenServiceSucceeds()
    {
        var entry = new CallLogEntryDto(Guid.NewGuid(), CompanyId, "Иван", "pitch", "ok", DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow, null);
        _companyService
            .CreateCallLogEntryAsync(UserId, CompanyId, Arg.Any<CreateCallLogEntryRequestDto>(), Arg.Any<CancellationToken>())
            .Returns(entry);

        var result = await _controller.CreateCallLogEntry(CompanyId, CreateLogRequest(), CancellationToken.None);

        result.Result.Should().BeOfType<CreatedResult>();
    }
}
