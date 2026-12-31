// Copyright (c) 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified to document the public names of bound call query properties (2026-12-31).

using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Anex.Contracts.Telemetry;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Anex.Gateway.OpenApi;

public sealed class ContractSchemaTransformer : IOpenApiDocumentTransformer
{
    private static readonly Dictionary<string, Type> Types = LoadTypes();
    private static readonly Dictionary<string, Type> Enums = Types.Values.Where(type => type.IsEnum)
        .GroupBy(type => type.Name).ToDictionary(group => group.Key, group => group.First());

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        if (document.Components?.Schemas is not { } schemas)
        {
            return Task.CompletedTask;
        }

        foreach (var (name, schema) in schemas)
        {
            if (schema is not OpenApiSchema concrete)
            {
                continue;
            }

            if (Enums.TryGetValue(name, out var enumType))
            {
                concrete.Type = JsonSchemaType.String;
                concrete.Format = null;
                concrete.Enum = Enum.GetNames(enumType)
                    .Select(value => (JsonNode)JsonValue.Create(JsonNamingPolicy.CamelCase.ConvertName(value))!)
                    .ToList();
                continue;
            }

            if (Types.TryGetValue(name, out var clrType) && concrete.Properties is not null)
            {
                AlignRequiredProperties(clrType, concrete);
            }
        }

        var queryNames = typeof(CallQuery).GetProperties().ToDictionary(property => property.Name,
            property => property.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name);
        var callPaths = context.DescriptionGroups.SelectMany(group => group.Items)
            .Where(description => description.ActionDescriptor.Parameters.Any(parameter => parameter.ParameterType == typeof(CallQuery)))
            .Select(description => description.RelativePath?.TrimStart('/')).ToHashSet();
        foreach (var (path, item) in document.Paths)
        {
            if (!callPaths.Contains(path.TrimStart('/')) || item.Operations is not { } operations) continue;
            foreach (var parameter in operations.Values.SelectMany(operation => operation.Parameters ?? []).OfType<OpenApiParameter>())
            {
                if (parameter.In == ParameterLocation.Query && parameter.Name is { } name &&
                    queryNames.TryGetValue(name, out var publicName))
                {
                    parameter.Name = publicName;
                }
            }
        }
        return Task.CompletedTask;
    }

    private static void AlignRequiredProperties(Type clrType, OpenApiSchema schema)
    {
        var properties = clrType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(property => new
            {
                property,
                JsonName = property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ??
                    JsonNamingPolicy.CamelCase.ConvertName(property.Name)
            })
            .ToDictionary(item => item.JsonName, item => item.property, StringComparer.Ordinal);
        var required = schema.Required?.ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>(StringComparer.Ordinal);
        var nullability = new NullabilityInfoContext();
        foreach (var propertyName in schema.Properties!.Keys)
        {
            if (!properties.TryGetValue(propertyName, out var property))
            {
                continue;
            }

            if (nullability.Create(property).ReadState != NullabilityState.NotNull)
            {
                required.Remove(propertyName);
            }
            else
            {
                required.Add(propertyName);
            }
        }

        schema.Required = required;
    }

    private static Dictionary<string, Type> LoadTypes()
    {
        var assemblies = new[]
        {
            typeof(Anex.Contracts.Common.ContractJson).Assembly,
            typeof(Anex.Domain.EntityStatus).Assembly,
            typeof(Anex.Application.Common.ApplicationException).Assembly,
            typeof(Program).Assembly
        };
        var result = new Dictionary<string, Type>(StringComparer.Ordinal);
        foreach (var assembly in assemblies)
        {
            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                types = exception.Types.Where(type => type is not null).ToArray()!;
            }

            foreach (var type in types.Where(type => type.IsPublic && (type.IsEnum || type.GetProperties().Length > 0)))
            {
                result.TryAdd(type.Name, type);
            }
        }

        return result;
    }
}
