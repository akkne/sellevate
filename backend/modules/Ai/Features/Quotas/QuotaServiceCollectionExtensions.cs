using Sellevate.Ai.Features.Quotas.Services.Abstract;
using Sellevate.Ai.Features.Quotas.Services.Implementation;
using Sellevate.Ai.Infrastructure.Configuration;

namespace Sellevate.Ai.Features.Quotas;

/// <summary>
/// Registers the quota feature: the allowance reader/writer, the meter every provider call passes
/// through, and the handler that turns a refusal into a status code.
/// </summary>
public static class QuotaServiceCollectionExtensions
{
    public static IServiceCollection AddQuotaFeatureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<AiQuotaConfiguration>(configuration.GetSection(AiQuotaConfiguration.SectionName));

        services.AddScoped<AiWorkloadContext>();

        services.AddScoped<IAiQuotaService, AiQuotaService>();
        services.AddScoped<IAiSpendMeter, AiSpendMeter>();
        services.AddExceptionHandler<AiQuotaExceptionHandler>();

        return services;
    }
}
