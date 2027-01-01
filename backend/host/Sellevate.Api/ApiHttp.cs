using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.IdentityModel.Tokens;
using Prometheus;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Api;

internal static class ApiHttp
{
    /// <summary>
    /// Configures public HTTP operations and the separate internal Prometheus listener.
    /// </summary>
    internal static void AddApiHttp(
        this IServiceCollection services,
        IConfiguration configuration,
        IReadOnlyList<ApiModules.Module> modules,
        bool development)
    {
        var key = configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < 32
            || key.TrimStart().StartsWith("CHANGE_ME", StringComparison.OrdinalIgnoreCase)
            || key.TrimStart().StartsWith("REPLACE_WITH_", StringComparison.OrdinalIgnoreCase)
            || key.TrimStart().StartsWith("INJECTED_FROM_ENV", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Set Jwt:Key to the installation's signing key (at least 32 bytes).");
        }

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = configuration["Jwt:Issuer"],
                    ValidateAudience = true,
                    ValidAudience = configuration["Jwt:Audience"],
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
                };
            });
        services.AddAuthorization(AuthorizationPolicies.Register);
        var origins = (configuration["Frontend:Url"] ?? "http://localhost:3000")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(origin => origin.TrimEnd('/')).ToArray();
        services.AddCors(options => options.AddDefaultPolicy(policy =>
            policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

        services.AddControllers()
            .ConfigureApplicationPartManager(parts =>
            {
                parts.ApplicationParts.Clear();
                foreach (var module in modules)
                {
                    parts.ApplicationParts.Add(new AssemblyPart(module.Assembly));
                }
            })
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new ModuleEnumConverter()));

        if (development)
        {
            services.AddEndpointsApiExplorer();
            services.AddSwaggerGen(options =>
            {
                options.CustomSchemaIds(SchemaId);
                options.SchemaFilter<RecordValidationSchemaFilter>();
            });
        }

        var metrics = configuration.GetSection("Metrics");
        if (metrics.GetValue<int>("Port") > 0)
        {
            services.AddMetricServer(options => metrics.Bind(options));
        }
    }

    private static string SchemaId(Type type)
    {
        var name = (type.FullName ?? type.Name).Split('`')[0].Replace('+', '.');
        return type.IsGenericType
            ? name + "_" + string.Join("_", type.GetGenericArguments().Select(SchemaId))
            : name.Replace("[]", "Array", StringComparison.Ordinal);
    }

    /// <summary>
    /// Only three former HTTP applications used textual enum values. Other API clients rely on numbers.
    /// </summary>
    private sealed class ModuleEnumConverter : JsonConverterFactory
    {
        private readonly JsonStringEnumConverter _strings = new();

        public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
            => _strings.CreateConverter(typeToConvert, options);

        public override bool CanConvert(Type typeToConvert)
            => typeToConvert.IsEnum
                && (typeToConvert.Assembly.GetName().Name is "Sellevate.Ai" or "Sellevate.Company" or "Sellevate.Organization"
                    || typeToConvert.Namespace == "Sellevate.BuildingBlocks.Contracts.Ai");
    }
}
