using Prometheus;
using Sellevate.Api;
using Sellevate.BuildingBlocks.HealthChecks;
using Sellevate.BuildingBlocks.Identity;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Serilog;

const string migrateSwitch = "--migrate-only";
var migrateOnly = args.Contains(migrateSwitch, StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(argument => argument != migrateSwitch).ToArray());
var configuration = builder.Configuration;
var testing = builder.Environment.IsEnvironment("Testing");
var modules = ApiModules.Select(testing ? configuration["Testing:Module"] : null);
var initialize = migrateOnly || configuration.GetValue<bool>("Database:Initialize");
var runWorkers = !migrateOnly && configuration.GetValue("BackgroundJobs:Enabled", true);

builder.AddApiLogging();
builder.Services.AddSharedInfrastructure(configuration);
builder.Services.AddSingleton(new ModuleDatabase(modules));
builder.Services.AddSingleton<IMonolithActivation>(services => services.GetRequiredService<ModuleDatabase>());
foreach (var module in modules)
{
    module.Register(builder.Services, configuration, runWorkers);
}

if (!migrateOnly)
{
    builder.Services.AddApiHttp(configuration, modules, builder.Environment.IsDevelopment());
}

var app = builder.Build();
var database = app.Services.GetRequiredService<ModuleDatabase>();
if (initialize)
{
    await database.InitializeAsync(app);
}

if (migrateOnly)
{
    await app.DisposeAsync();
    return;
}

if (!testing)
{
    await database.CheckAsync(app.Configuration, app.Lifetime.ApplicationStopping);
}

app.UseRouting();
app.UseHttpMetrics();
app.UseSerilogRequestLogging();
app.UseCors();
app.UseExceptionHandler();
app.Use(static (context, next) =>
{
    var headers = context.Request.Headers;
    headers.Remove(IdentityHeaders.UserId);
    headers.Remove(IdentityHeaders.UserRole);
    headers.Remove(IdentityHeaders.OrganizationId);
    headers.Remove("X-Internal-Service-Secret");
    return next(context);
});
app.UseAuthentication();
app.UseAuthorization();
app.UseSellevateTenantContext();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapSellevateHealthChecks();
app.MapControllers();
await app.RunAsync();

/// <summary>Entry point for end-to-end tests with the real authentication and routing pipeline.</summary>
public partial class Program { }
