namespace Sellevate.Ai.Infrastructure.Learning;

internal static class LearningClientServiceCollectionExtensions
{
    public static IServiceCollection AddLearningLookups(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AiLearningLookupOptions>(configuration.GetSection(AiLearningLookupOptions.SectionName));
        services.AddSingleton<SkillCatalogCache>();
        services.AddScoped<IAssignmentPracticeContextClient, AssignmentPracticeContextClient>();
        services.AddScoped<ISkillLookupClient, SkillLookupClient>();
        return services;
    }
}
