using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.OpenApi.Models;
using Microsoft.OpenApi.Writers;
using Sellevate.Api;
using Sellevate.BuildingBlocks.Identity;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Codex.Features.Completions;
using Sellevate.Identity.Features.PlatformAdmin.Models;
using Swashbuckle.AspNetCore.Swagger;

namespace Sellevate.Contracts;

internal static class HttpContracts
{
    internal static async Task WriteAsync(string directory, IReadOnlyList<ApiModules.Module> modules)
    {
        Directory.CreateDirectory(directory);
        await using var api = BuildApp(modules);
        WriteDocuments(directory, api, modules.Select(module => module.Assembly), adapter: false);
        await using var adapter = BuildApp([]);
        WriteDocuments(directory, adapter, [typeof(CompletionsController).Assembly], adapter: true);
    }

    /// <summary>Use the actual MVC application parts, JSON rules and schema IDs without opening a socket.</summary>
    private static WebApplication BuildApp(IReadOnlyList<ApiModules.Module> modules)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection();
        if (modules.Count == 0)
        {
            builder.Services.AddControllers().ConfigureApplicationPartManager(parts => parts.ApplicationParts.Clear())
                .AddApplicationPart(typeof(CompletionsController).Assembly);
            builder.Services.AddSwaggerGen(options =>
            {
                options.SwaggerDoc("codex", new OpenApiInfo { Title = "Sellevate.Codex", Version = "v1" });
                options.CustomSchemaIds(type => type.FullName?.Replace("+", ".") ?? type.Name);
            });
        }
        else
        {
            builder.Configuration["Jwt:Key"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            builder.Services.AddApiHttp(builder.Configuration, modules, development: true);
            builder.Services.ConfigureSwaggerGen(options =>
            {
                foreach (var module in modules)
                {
                    options.SwaggerDoc(Slug(module.Assembly),
                        new OpenApiInfo { Title = module.Assembly.GetName().Name!, Version = "v1" });
                }

                options.DocInclusionPredicate((document, description) => Slug(Owner(description)) == document);
            });
        }

        var app = builder.Build();
        app.MapControllers();
        return app;
    }

    private static Assembly Owner(ApiDescription description)
        => ((ControllerActionDescriptor)description.ActionDescriptor).ControllerTypeInfo.Assembly;

    private static string Slug(Assembly assembly) => assembly.GetName().Name!.Split('.').Last().ToLowerInvariant();

    private static void WriteDocuments(string directory, WebApplication app, IEnumerable<Assembly> assemblies, bool adapter)
    {
        var descriptions = app.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>()
            .ApiDescriptionGroups.Items.SelectMany(group => group.Items).ToArray();
        var expected = adapter ? 1 : 337;
        if (descriptions.Length != expected
            || descriptions.DistinctBy(route => (route.HttpMethod, route.RelativePath)).Count() != expected)
        {
            throw new InvalidOperationException($"Проверьте набор маршрутов, ожидается {expected} уникальных операций.");
        }

        foreach (var assembly in assemblies.OrderBy(Slug, StringComparer.Ordinal))
        {
            var name = assembly.GetName().Name;
            var slug = Slug(assembly);
            var document = app.Services.GetRequiredService<ISwaggerProvider>().GetSwagger(slug);
            var actions = descriptions.Where(description => Owner(description) == assembly)
                .OrderBy(route => route.RelativePath, StringComparer.Ordinal)
                .ThenBy(route => route.HttpMethod, StringComparer.Ordinal).ToArray();
            if (actions.Length == 0 || document.Paths.Sum(path => path.Value.Operations.Count) != actions.Length)
            {
                throw new InvalidOperationException($"Описание OpenAPI не совпадает с MVC для {name}.");
            }

            var routes = new StringBuilder($"# HTTP {name}\n\n");
            routes.AppendLine("| Метод | Маршрут | Доступ и политики |");
            routes.AppendLine("| --- | --- | --- |");
            foreach (var description in actions)
            {
                var policies = Access(description, adapter);
                routes.AppendLine($"| {description.HttpMethod} | `/{description.RelativePath}` | {policies} |");
            }

            File.WriteAllText(Path.Combine(directory, slug + ".md"), routes.ToString().ReplaceLineEndings("\n"));
            using var writer = new StringWriter();
            document.SerializeAsV3(new OpenApiJsonWriter(writer));
            File.WriteAllText(Path.Combine(directory, slug + ".json"), writer.ToString().ReplaceLineEndings("\n") + "\n");
            Console.WriteLine($"{name} · {actions.Length} HTTP");
        }
    }

    private static string Access(ApiDescription description, bool adapter)
    {
        var action = (ControllerActionDescriptor)description.ActionDescriptor;
        var metadata = action.EndpointMetadata;
        var internalOnly = action.FilterDescriptors.Any(filter => filter.Filter is TypeFilterAttribute attribute
            && attribute.ImplementationType == typeof(InternalServiceAuthFilter));
        if (adapter != internalOnly || adapter != (description.RelativePath == "internal/completions")
            || (adapter && description.HttpMethod != "POST"))
        {
            throw new InvalidOperationException($"Проверьте служебный маршрут {description.RelativePath}.");
        }

        if (adapter)
        {
            return "Межсервисный ключ";
        }

        var access = metadata.OfType<IAuthorizeData>()
            .Select(attribute => attribute.Policy ?? attribute.Roles ?? "JWT").Distinct().ToList();
        if (metadata.OfType<IAllowAnonymous>().Any() || access.Count == 0)
        {
            access = ["Публичный"];
        }

        if (metadata.OfType<TenantScopedAttribute>().Any())
        {
            access.Add("Контекст организации");
        }

        CheckTenantBoundary(description, access);
        return string.Join(", ", access);
    }

    /// <summary>Also inspect what MVC actually binds, independently of source filenames.</summary>
    private static void CheckTenantBoundary(ApiDescription description, List<string> access)
    {
        foreach (var parameter in description.ParameterDescriptions)
        {
            if (parameter.Source == BindingSource.Body && HasOrganization(parameter.Type, []))
            {
                if (access.Contains(AuthorizationPolicies.RequireSuperAdministrator)
                    && (description.HttpMethod, description.RelativePath) switch
                    {
                        ("POST", "admin/platform/impersonation") => parameter.Type == typeof(CreateImpersonationRequestDto),
                        ("PUT", "admin/platform/users/{userId}/team") => parameter.Type == typeof(SetTeamMembershipRequestDto),
                        ("POST", "admin/platform/organizations/bootstrap-admin") => parameter.Type == typeof(BootstrapOrganizationAdminRequestDto),
                        _ => false,
                    })
                {
                    continue;
                }

                throw new InvalidOperationException($"Запрос {description.RelativePath} передаёт организацию в теле.");
            }

            if ((string.Equals(parameter.Name, "organizationId", StringComparison.OrdinalIgnoreCase)
                || string.Equals(parameter.Name, IdentityHeaders.OrganizationId, StringComparison.OrdinalIgnoreCase))
                && !(parameter.Source == BindingSource.Path && description.HttpMethod == "GET"
                    && description.RelativePath == "admin/ai-quota/{organizationId}"
                    && access.Contains(AuthorizationPolicies.RequirePlatformAdministrator)))
            {
                throw new InvalidOperationException($"Недопустимый параметр организации в {description.RelativePath}.");
            }
        }
    }

    private static bool HasOrganization(Type type, HashSet<Type> seen)
    {
        if (!seen.Add(type))
        {
            return false;
        }

        if (type.IsArray)
        {
            return HasOrganization(type.GetElementType()!, seen);
        }

        return type.GetGenericArguments().Any(item => HasOrganization(item, seen))
            || (type.Namespace?.StartsWith("Sellevate.", StringComparison.Ordinal) == true
                && type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                    .Any(property => (property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? property.Name)
                        .Equals("OrganizationId", StringComparison.OrdinalIgnoreCase)
                        || HasOrganization(property.PropertyType, seen)));
    }
}
