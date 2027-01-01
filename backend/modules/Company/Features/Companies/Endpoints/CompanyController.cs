using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Company.Common.Constants;
using Sellevate.Company.Features.Companies.Constants;
using Sellevate.Company.Features.Companies.Exceptions;
using Sellevate.Company.Features.Companies.Models;
using Sellevate.Company.Features.Companies.Services.Abstract;
using AiContracts = Sellevate.BuildingBlocks.Contracts.Ai;

namespace Sellevate.Company.Features.Companies.Endpoints;

/// <summary>
/// CRM endpoints resolve the caller from the token. Missing and inaccessible companies both
/// return 404. AI quota and provider failures preserve the existing 503 response shape.
/// </summary>
[ApiController]
[TenantScoped]
[Authorize]
public sealed class CompanyController(ICompanyService companyService) : ControllerBase
{
    [HttpGet(CompanyRouteTemplates.Companies)]
    public async Task<ActionResult<IReadOnlyList<CompanySummaryDto>>> ListCompanies(
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var companies = await companyService.ListCompaniesAsync(userId, search, cancellationToken);
        return Ok(companies);
    }

    [HttpPost(CompanyRouteTemplates.Companies)]
    public async Task<ActionResult<CompanyDetailDto>> CreateCompany(
        [FromBody] CreateCompanyRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var company = await companyService.CreateCompanyAsync(userId, request, cancellationToken);
        return Created(CompanyRouteTemplates.CompanyLocation(company.Id), company);
    }

    [HttpGet(CompanyRouteTemplates.CompanyById)]
    public async Task<ActionResult<CompanyDetailDto>> GetCompany(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var company = await companyService.GetCompanyAsync(userId, companyId, cancellationToken);
        if (company is null)
        {
            return NotFound();
        }

        return Ok(company);
    }

    [HttpPut(CompanyRouteTemplates.CompanyById)]
    public async Task<ActionResult<CompanyDetailDto>> UpdateCompany(
        Guid companyId,
        [FromBody] UpdateCompanyRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var company = await companyService.UpdateCompanyAsync(userId, companyId, request, cancellationToken);
        if (company is null)
        {
            return NotFound();
        }

        return Ok(company);
    }

    [HttpPut(CompanyRouteTemplates.CompanyStatus)]
    public async Task<ActionResult<CompanyDetailDto>> UpdateCompanyStatus(
        Guid companyId,
        [FromBody] UpdateCompanyStatusRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var company = await companyService.UpdateCompanyStatusAsync(userId, companyId, request, cancellationToken);
            if (company is null)
            {
                return NotFound();
            }

            return Ok(company);
        }
        catch (ArgumentException argumentException)
        {
            return BadRequest(new { message = argumentException.Message });
        }
    }

    [HttpPut(CompanyRouteTemplates.CompanyFollowUp)]
    public async Task<ActionResult<CompanyDetailDto>> UpdateCompanyFollowUp(
        Guid companyId,
        [FromBody] UpdateCompanyFollowUpRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var company = await companyService.UpdateCompanyFollowUpAsync(userId, companyId, request, cancellationToken);
        if (company is null)
        {
            return NotFound();
        }

        return Ok(company);
    }

    [HttpPost(CompanyRouteTemplates.CompanyBriefing)]
    public async Task<IActionResult> GenerateBriefing(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var briefing = await companyService.GenerateBriefingAsync(userId, companyId, cancellationToken);
            if (briefing is null)
            {
                return NotFound();
            }

            return Ok(briefing);
        }
        catch (AiContracts.AiOperationException exception)
        {
            return AiFailure(exception.Failure);
        }
    }

    [HttpGet(CompanyRouteTemplates.CompanyBriefing)]
    public async Task<IActionResult> GetBriefing(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var briefing = await companyService.GetBriefingAsync(userId, companyId, cancellationToken);
        if (briefing is null)
        {
            return NotFound();
        }

        if (briefing.Content is null)
        {
            return NoContent();
        }

        return Ok(briefing);
    }

    [HttpGet(CompanyRouteTemplates.CompanyReadiness)]
    public async Task<IActionResult> GetReadiness(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var readiness = await companyService.GetReadinessAsync(userId, companyId, cancellationToken);
            if (readiness is null)
            {
                return NotFound();
            }

            if (readiness.Score is null)
            {
                return NoContent();
            }

            return Ok(readiness);
        }
        catch (AiContracts.AiOperationException exception)
        {
            return AiFailure(exception.Failure);
        }
    }

    [HttpDelete(CompanyRouteTemplates.CompanyById)]
    public async Task<IActionResult> DeleteCompany(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var deleted = await companyService.DeleteCompanyAsync(userId, companyId, cancellationToken);
        if (!deleted)
        {
            return NotFound();
        }

        return NoContent();
    }

    [HttpPost(CompanyRouteTemplates.CompanyCallLogParse)]
    public async Task<IActionResult> ParseCallLog(
        Guid companyId,
        [FromBody] ParseCallLogRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var parsed = await companyService.ParseCallLogAsync(userId, companyId, request, cancellationToken);
            if (parsed is null)
            {
                return NotFound();
            }

            return Ok(parsed);
        }
        catch (AiContracts.AiOperationException exception)
        {
            return AiFailure(exception.Failure);
        }
    }

    [HttpGet(CompanyRouteTemplates.CompanyCallLogs)]
    public async Task<ActionResult<IReadOnlyList<CallLogEntryDto>>> ListCallLogEntries(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var entries = await companyService.ListCallLogEntriesAsync(userId, companyId, cancellationToken);
        if (entries is null)
        {
            return NotFound();
        }

        return Ok(entries);
    }

    [HttpPost(CompanyRouteTemplates.CompanyCallLogs)]
    public async Task<ActionResult<CallLogEntryDto>> CreateCallLogEntry(
        Guid companyId,
        [FromBody] CreateCallLogEntryRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var entry = await companyService.CreateCallLogEntryAsync(userId, companyId, request, cancellationToken);
            if (entry is null)
            {
                return NotFound();
            }

            return Created(CompanyRouteTemplates.CallLogLocation(companyId, entry.Id), entry);
        }
        catch (ContactNotFoundInCompanyException contactNotFoundException)
        {
            return BadRequest(new { code = ContactNotFoundInCompanyException.Code, message = contactNotFoundException.Message });
        }
    }

    [HttpPut(CompanyRouteTemplates.CompanyCallLogById)]
    public async Task<ActionResult<CallLogEntryDto>> UpdateCallLogEntry(
        Guid companyId,
        Guid logId,
        [FromBody] UpdateCallLogEntryRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var entry = await companyService.UpdateCallLogEntryAsync(userId, companyId, logId, request, cancellationToken);
            if (entry is null)
            {
                return NotFound();
            }

            return Ok(entry);
        }
        catch (ContactNotFoundInCompanyException contactNotFoundException)
        {
            return BadRequest(new { code = ContactNotFoundInCompanyException.Code, message = contactNotFoundException.Message });
        }
    }

    [HttpDelete(CompanyRouteTemplates.CompanyCallLogById)]
    public async Task<IActionResult> DeleteCallLogEntry(
        Guid companyId,
        Guid logId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var deleted = await companyService.DeleteCallLogEntryAsync(userId, companyId, logId, cancellationToken);
        if (!deleted)
        {
            return NotFound();
        }

        return NoContent();
    }

    [HttpPost(CompanyRouteTemplates.CompanyPracticeCalls)]
    public async Task<ActionResult<PracticeCallDto>> CreatePracticeCall(
        Guid companyId,
        [FromBody] CreatePracticeCallRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var practiceCall = await companyService.CreatePracticeCallAsync(userId, companyId, request, cancellationToken);
        if (practiceCall is null)
        {
            return NotFound();
        }

        return Created(CompanyRouteTemplates.PracticeCallLocation(companyId, practiceCall.Id), practiceCall);
    }

    [HttpGet(CompanyRouteTemplates.CompanyPracticeCalls)]
    public async Task<ActionResult<IReadOnlyList<PracticeCallDto>>> ListPracticeCalls(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var practiceCalls = await companyService.ListPracticeCallsAsync(userId, companyId, cancellationToken);
        if (practiceCalls is null)
        {
            return NotFound();
        }

        return Ok(practiceCalls);
    }

    [HttpGet(CompanyRouteTemplates.CompanyRecentGoals)]
    public async Task<ActionResult<IReadOnlyList<string>>> GetRecentGoals(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var goals = await companyService.GetRecentGoalsAsync(userId, companyId, cancellationToken);
        if (goals is null)
        {
            return NotFound();
        }

        return Ok(goals);
    }

    [HttpGet(CompanyRouteTemplates.CompanyContacts)]
    public async Task<ActionResult<IReadOnlyList<CompanyContactDto>>> ListContacts(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var contacts = await companyService.ListContactsAsync(userId, companyId, cancellationToken);
        if (contacts is null)
        {
            return NotFound();
        }

        return Ok(contacts);
    }

    [HttpPost(CompanyRouteTemplates.CompanyContacts)]
    public async Task<ActionResult<CompanyContactDto>> CreateContact(
        Guid companyId,
        [FromBody] CreateCompanyContactRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var contact = await companyService.CreateContactAsync(userId, companyId, request, cancellationToken);
        if (contact is null)
        {
            return NotFound();
        }

        return Created(CompanyRouteTemplates.ContactLocation(companyId, contact.Id), contact);
    }

    [HttpPut(CompanyRouteTemplates.CompanyContactById)]
    public async Task<ActionResult<CompanyContactDto>> UpdateContact(
        Guid companyId,
        Guid contactId,
        [FromBody] UpdateCompanyContactRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var contact = await companyService.UpdateContactAsync(userId, companyId, contactId, request, cancellationToken);
        if (contact is null)
        {
            return NotFound();
        }

        return Ok(contact);
    }

    [HttpDelete(CompanyRouteTemplates.CompanyContactById)]
    public async Task<IActionResult> DeleteContact(
        Guid companyId,
        Guid contactId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var deleted = await companyService.DeleteContactAsync(userId, companyId, contactId, cancellationToken);
        if (!deleted)
        {
            return NotFound();
        }

        return NoContent();
    }

    [HttpGet(CompanyRouteTemplates.CompanyPersonas)]
    public async Task<ActionResult<IReadOnlyList<CompanyPersonaDto>>> ListPersonas(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var personas = await companyService.ListPersonasAsync(userId, companyId, cancellationToken);
        if (personas is null)
        {
            return NotFound();
        }

        return Ok(personas);
    }

    [HttpPost(CompanyRouteTemplates.CompanyPersonas)]
    public async Task<ActionResult<CompanyPersonaDto>> CreatePersona(
        Guid companyId,
        [FromBody] CreateCompanyPersonaRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var persona = await companyService.CreatePersonaAsync(userId, companyId, request, cancellationToken);
        if (persona is null)
        {
            return NotFound();
        }

        return Created(CompanyRouteTemplates.PersonaLocation(companyId, persona.Id), persona);
    }

    [HttpDelete(CompanyRouteTemplates.CompanyPersonaById)]
    public async Task<IActionResult> DeletePersona(
        Guid companyId,
        Guid personaId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        var deleted = await companyService.DeletePersonaAsync(userId, companyId, personaId, cancellationToken);
        if (!deleted)
        {
            return NotFound();
        }

        return NoContent();
    }

    [HttpPost(CompanyRouteTemplates.CompanyPersonaGenerate)]
    public async Task<IActionResult> GeneratePersona(
        Guid companyId,
        [FromBody] GenerateCompanyPersonaRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var persona = await companyService.GeneratePersonaAsync(userId, companyId, request, cancellationToken);
            if (persona is null)
            {
                return NotFound();
            }

            return Ok(persona);
        }
        catch (AiContracts.AiOperationException exception)
        {
            return AiFailure(exception.Failure);
        }
    }

    /// <summary>
    /// Reads the caller's user id from the validated access token. Returns false — never throws and
    /// never falls back to a default id — when the token carries no parseable subject, so a
    /// malformed-but-signed token cannot be mistaken for a real user.
    /// </summary>
    private bool TryGetCurrentUserId(out Guid userId)
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(claim, out userId);
    }

    /// <summary>
    /// Existing CRM clients display a 503 with a message for unavailable AI operations.
    /// </summary>
    private IActionResult AiFailure(AiContracts.AiFailure failure)
    {
        if (failure == AiContracts.AiFailure.AccessDenied)
        {
            return Forbid();
        }

        var message = failure == AiContracts.AiFailure.QuotaExceeded
            ? CompanyErrorMessages.AiQuotaReached
            : CompanyErrorMessages.AiServiceUnavailable;
        return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message });
    }
}
