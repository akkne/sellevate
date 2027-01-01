using Microsoft.EntityFrameworkCore;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Company.Features.Companies;
using Sellevate.Company.Features.Companies.FollowUpReminders;
using Sellevate.Company.Features.Companies.Services.Abstract;
using Sellevate.Company.Features.Companies.Services.Implementation;
using Sellevate.Company.Infrastructure.Data;

namespace Sellevate.Company;

public static class CompanyModule
{
    public static IServiceCollection AddCompanyModule(
        this IServiceCollection services,
        IConfiguration configuration,
        bool runWorkers)
    {
        services.AddModuleDbContext<CompanyDbContext>((provider, options) =>
            options.UseModulePostgres<CompanyDbContext>(provider, configuration)
                .AddInterceptors(
                    provider.GetRequiredService<TenantSaveChangesInterceptor>(),
                    provider.GetRequiredService<TenantConnectionInterceptor>()));

        services.Configure<CompanyServiceOptions>(configuration.GetSection(CompanyServiceOptions.SectionName));
        services.AddScoped<ICompanyService, CompanyService>();
        services.Configure<FollowUpReminderOptions>(configuration.GetSection(FollowUpReminderOptions.SectionName));
        services.AddScoped<IFollowUpReminderService, FollowUpReminderService>();
        if (runWorkers)
        {
            services.AddHostedService<FollowUpReminderBackgroundService>();
        }

        return services;
    }
}
