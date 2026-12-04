using Microsoft.Extensions.Options;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Learning.Infrastructure.Configuration;

namespace Sellevate.Learning.Infrastructure.Ai;

/// <summary>Checks an exercise connection in AI using the learner's authenticated identity.</summary>
public sealed class ExerciseCallAccessClient(HttpClient httpClient, IOptions<AiServiceConfiguration> options, ITenantContext tenantContext)
{
    public sealed record Allowance(long RemainingMs, bool Connected);

    public async Task<Allowance> ReadAsync(Guid exerciseId, Guid connection, string authorization, CancellationToken cancellationToken)
    {
        var path = $"{options.Value.BaseUrl.TrimEnd('/')}/dialog/voice/exercises/{exerciseId}/calls/{connection}";
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("Authorization", authorization);
        AiCallHeaders.Apply(request, tenantContext, AiCallHeaders.InteractiveWorkload);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Allowance>(cancellationToken)
            ?? throw new HttpRequestException("Missing call allowance.");
    }
}
