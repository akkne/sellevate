using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.BuildingBlocks.DependencyInjection;

public static class BuildingBlocksServiceCollectionExtensions
{
    /// <summary>Register once per host alongside AddSellevateTenancy.</summary>
    public static IServiceCollection AddSellevateEventing(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(configuration);
        services.AddLogging();
        services.AddSingleton<LocalEventDispatcher>();
        services.AddScoped<ModuleEvents>();
        services.AddScoped(typeof(IModuleQueries<>), typeof(ModuleQueries<>));
        services.AddScoped<IModuleEvents>(provider => provider.GetRequiredService<ModuleEvents>());
        services.AddScoped<IEventPublisher>(provider => provider.GetRequiredService<ModuleEvents>());
        services.AddScoped<ModuleEventInterceptor>();
        return services;
    }

    /// <summary>
    /// Adds the module's normal EF options plus a scoped event interceptor. A handler
    /// borrows the originating connection and transaction before its first query.
    /// </summary>
    /// <remarks>
    /// Even a single INSERT needs a transaction for the RLS interceptor's SET LOCAL.
    /// </remarks>
    public static IServiceCollection AddModuleDbContext<TContext>(
        this IServiceCollection services, Action<IServiceProvider, DbContextOptionsBuilder> configure)
        where TContext : DbContext
    {
        services.AddDbContext<TContext>((provider, options) =>
        {
            var interceptor = provider.GetRequiredService<ModuleEventInterceptor>();
            options.AddInterceptors(interceptor.Capture);
            configure(provider, options);
            options.ReplaceService<IRelationalTransactionFactory, RelationalTransactionFactory, ModuleTransactionFactory>();
            options.AddInterceptors(interceptor);
        });
        services.Replace(ServiceDescriptor.Scoped<TContext>(provider =>
        {
            var context = ActivatorUtilities.CreateInstance<TContext>(provider);
            if (context.Database.IsRelational())
            {
                context.Database.AutoTransactionBehavior = AutoTransactionBehavior.Always;
            }

            if (provider.GetRequiredService<ModuleEvents>().Joined is { } owner)
            {
                owner.EnsureValid();
                var connection = owner.Transaction.Connection
                    ?? throw new InvalidOperationException("The originating transaction is no longer active.");
                context.Database.SetDbConnection(connection, contextOwnsConnection: false);
                context.Database.UseTransaction(owner.Transaction);
            }

            return context;
        }));
        return services;
    }

    /// <summary>
    /// Registers <see cref="TenantContext"/> (scoped, as both itself and <see cref="ITenantContext"/>),
    /// the write-guard <see cref="TenantSaveChangesInterceptor"/>, and the RLS
    /// <see cref="TenantConnectionInterceptor"/>. A consuming service still has to add whichever
    /// interceptors it needs to its own <see cref="Microsoft.EntityFrameworkCore.DbContext"/> via
    /// <c>AddInterceptors</c> (never register that <c>DbContext</c> with EF Core's pooled context
    /// helper — see docs/code-style.md) and populate <see cref="ITenantContext"/> per request/job.
    /// </summary>
    public static IServiceCollection AddSellevateTenancy(this IServiceCollection services)
    {
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(serviceProvider => serviceProvider.GetRequiredService<TenantContext>());
        services.AddScoped<TenantSaveChangesInterceptor>();
        services.AddScoped<TenantConnectionInterceptor>();
        return services;
    }
}
