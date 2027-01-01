using System.Reflection;
using Sellevate.Ai;
using Sellevate.Ai.Infrastructure.Data;
using Sellevate.Analytics;
using Sellevate.Company;
using Sellevate.Company.Infrastructure.Data;
using Sellevate.Gamification;
using Sellevate.Gamification.Infrastructure.Data;
using Sellevate.Identity;
using Sellevate.Identity.Infrastructure.Data;
using Sellevate.Learning;
using Sellevate.Learning.Infrastructure.Data;
using Sellevate.Notification;
using Sellevate.Organization;
using Sellevate.Organization.Infrastructure.Data;
using Sellevate.Social;
using Sellevate.Social.Infrastructure.Data;

namespace Sellevate.Api;

/// <summary>Explicit composition root. Each module only references the shared contracts.</summary>
internal static class ApiModules
{
    internal sealed record Module(
        Assembly Assembly,
        Func<IServiceCollection, IConfiguration, bool, IServiceCollection> Register,
        SqlModule? Storage = null,
        Func<WebApplication, Task>? Seed = null);

    private static readonly Module[] All =
    [
        new(typeof(IdentityModule).Assembly, IdentityModule.AddIdentityModule,
            SqlModule.For<IdentityDbContext>(), IdentityModule.InitializeIdentityAsync),
        new(typeof(OrganizationModule).Assembly, OrganizationModule.AddOrganizationModule,
            SqlModule.For<OrganizationDbContext>()),
        new(typeof(AiModule).Assembly, AiModule.AddAiModule,
            SqlModule.For<AiDbContext>(), AiModule.InitializeAiAsync),
        new(typeof(CompanyModule).Assembly, CompanyModule.AddCompanyModule,
            SqlModule.For<CompanyDbContext>()),
        new(typeof(LearningModule).Assembly, LearningModule.AddLearningModule,
            SqlModule.For<LearningDbContext>(), LearningModule.InitializeLearningAsync),
        new(typeof(GamificationModule).Assembly, GamificationModule.AddGamificationModule,
            SqlModule.For<GamificationDbContext>(), GamificationModule.InitializeGamificationAsync),
        new(typeof(SocialModule).Assembly, SocialModule.AddSocialModule,
            SqlModule.For<SocialDbContext>(), SocialModule.InitializeSocialAsync),
        new(typeof(AnalyticsModule).Assembly, AnalyticsModule.AddAnalyticsModule),
        new(typeof(NotificationModule).Assembly, NotificationModule.AddNotificationModule),
    ];

    public static IReadOnlyList<Module> Select(string? testModule)
        => testModule switch
        {
            null or "" => All,
            "Identity" or "Analytics" => [All.Single(module => module.Assembly.GetName().Name == $"Sellevate.{testModule}")],
            _ => throw new InvalidOperationException("Unknown test module."),
        };
}
