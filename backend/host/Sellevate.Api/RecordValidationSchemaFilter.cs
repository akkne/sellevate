using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Sellevate.Api;

/// <summary>
/// MVC validates positional records on constructor parameters. Swashbuckle normally
/// looks at the generated properties, where MVC rejects validation attributes.
/// </summary>
internal sealed class RecordValidationSchemaFilter(IModelMetadataProvider metadata) : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (schema.Properties is not { Count: > 0 }
            || metadata.GetMetadataForType(context.Type).BoundConstructor?.BoundConstructorParameters is not { } parameters)
        {
            return;
        }

        foreach (var parameter in parameters)
        {
            if (parameter.ParameterName is not { } name || parameter.ModelType != typeof(string)
                || !schema.Properties.TryGetValue(JsonNamingPolicy.CamelCase.ConvertName(name), out var field))
            {
                continue;
            }

            foreach (var validator in parameter.ValidatorMetadata)
            {
                switch (validator)
                {
                    case RequiredAttribute { AllowEmptyStrings: false }:
                        schema.Required.Add(JsonNamingPolicy.CamelCase.ConvertName(name));
                        field.Nullable = false;
                        field.MinLength = Math.Max(1, field.MinLength ?? 0);
                        break;
                    case MinLengthAttribute minimum:
                        field.MinLength = Math.Max(minimum.Length, field.MinLength ?? 0);
                        break;
                    case MaxLengthAttribute { Length: > 0 } maximum:
                        field.MaxLength = maximum.Length;
                        break;
                }
            }
        }
    }
}
