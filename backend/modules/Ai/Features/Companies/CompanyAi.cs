using Sellevate.Ai.Common.Constants;
using Sellevate.Ai.Features.Companies.Services.Abstract;
using Sellevate.BuildingBlocks.Contracts.Ai;

namespace Sellevate.Ai.Features.Companies;

internal sealed class CompanyAi(
    AiOperation operation,
    IBriefingService briefing,
    IParseLogService log,
    IPersonaService persona,
    IReadinessService readiness,
    TimeProvider clock) : ICompanyAi
{
    public Task<BriefingResultDto> GenerateBriefingAsync(GenerateBriefingRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var contextLength =
            (long)(request.CompanyDescription?.Length ?? 0) +
            (request.Goal?.Length ?? 0) +
            (request.RecentCalls?.Sum(call =>
                (long)(call.ContactName?.Length ?? 0) +
                (call.Subject?.Length ?? 0) +
                (call.Outcome?.Length ?? 0)) ?? 0) +
            (request.FeedbackSummaries?.Sum(summary => (long)(summary?.Length ?? 0)) ?? 0);
        if (contextLength > AiRequestSizeLimits.MaximumSourceMaterialCharacters)
        {
            throw new AiOperationException(AiFailure.InvalidRequest);
        }

        return operation.RunAsync(async () =>
        {
            var content = await briefing.GenerateBriefingAsync(request, cancellationToken);
            return new BriefingResultDto(content, clock.GetUtcNow().UtcDateTime);
        }, cancellationToken);
    }

    public Task<ParsedCallLogDto> ParseLogAsync(ParseCallLogRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.RawText?.Length > AiRequestSizeLimits.MaximumPromptTextCharacters)
        {
            throw new AiOperationException(AiFailure.InvalidRequest);
        }

        return operation.RunAsync(() => log.ParseLogAsync(request.RawText ?? string.Empty, cancellationToken), cancellationToken);
    }

    public Task<GeneratedPersonaDto> GeneratePersonaAsync(GeneratePersonaRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.CompanyDescription?.Length > AiRequestSizeLimits.MaximumPromptTextCharacters)
        {
            throw new AiOperationException(AiFailure.InvalidRequest);
        }

        return operation.RunAsync(() => persona.GeneratePersonaAsync(request, cancellationToken), cancellationToken);
    }

    public Task<ReadinessResultDto?> GenerateReadinessAsync(GenerateReadinessRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.UserId != operation.RequireAccount())
        {
            throw new AiOperationException(AiFailure.AccessDenied);
        }

        if (request.SessionIds?.Count > AiRequestSizeLimits.MaximumSessionIdsPerRequest)
        {
            throw new AiOperationException(AiFailure.InvalidRequest);
        }

        return operation.RunAsync(() => readiness.GenerateReadinessAsync(request, cancellationToken), cancellationToken);
    }
}
