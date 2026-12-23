using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json.Nodes;
using Api.Common;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Api.Configurations.OpenApi;

internal sealed class ValidationRulesSchemaTransformer : IOpenApiSchemaTransformer
{
    private const string ErrorCodesExtension = "x-error-codes";

    private static readonly MethodInfo DescribeMethod =
        typeof(ValidationRulesSchemaTransformer).GetMethod(
            nameof(Describe),
            BindingFlags.NonPublic | BindingFlags.Static
        )!;

    private static readonly ConcurrentDictionary<
        (Type Entity, string Rule, Type Value),
        IReadOnlyList<RuleDescriptor>
    > Cache = new();

    public Task TransformAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        if (context.JsonPropertyInfo is not { } property)
        {
            return Task.CompletedTask;
        }

        var validatedBy = property
            .AttributeProvider?.GetCustomAttributes(inherit: true)
            .OfType<IValidatedBy>()
            .SingleOrDefault();

        if (validatedBy is null)
        {
            return Task.CompletedTask;
        }

        var descriptors = Cache.GetOrAdd(
            (validatedBy.Entity, validatedBy.Rule, property.PropertyType),
            static key => Resolve(key.Entity, key.Rule, key.Value)
        );

        Apply(schema, descriptors);
        return Task.CompletedTask;
    }

    private static IReadOnlyList<RuleDescriptor> Resolve(Type entity, string rule, Type value)
    {
        var ruleType = typeof(Rule<>).MakeGenericType(value);
        var method = entity.GetMethod(
            rule,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
            [ruleType]
        )
            ?? throw new InvalidOperationException(
                $"'{entity.Name}.{rule}' must be a static method taking a Rule<{value.Name}>."
            );

        if (method.ReturnType != ruleType)
        {
            throw new InvalidOperationException(
                $"'{entity.Name}.{rule}' must return a Rule<{value.Name}>."
            );
        }

        return (IReadOnlyList<RuleDescriptor>)
            DescribeMethod.MakeGenericMethod(value).Invoke(null, [method])!;
    }

    private static IReadOnlyList<RuleDescriptor> Describe<T>(MethodInfo method) =>
        Rule<T>.Describe(method.CreateDelegate<Func<Rule<T>, Rule<T>>>());

    private static void Apply(OpenApiSchema schema, IReadOnlyList<RuleDescriptor> descriptors)
    {
        var codes = new JsonObject();
        var customCodes = new JsonArray();

        foreach (var descriptor in descriptors)
        {
            switch (descriptor.Kind)
            {
                case RuleKind.MinLength when (int)descriptor.Value! > (schema.MinLength ?? 0):
                    schema.MinLength = (int)descriptor.Value!;
                    codes["minLength"] = descriptor.Code;
                    break;
                case RuleKind.MaxLength
                    when (int)descriptor.Value! < (schema.MaxLength ?? int.MaxValue):
                    schema.MaxLength = (int)descriptor.Value!;
                    codes["maxLength"] = descriptor.Code;
                    break;
                case RuleKind.Pattern:
                    schema.Pattern = (string)descriptor.Value!;
                    codes["pattern"] = descriptor.Code;
                    break;
                case RuleKind.Custom:
                    customCodes.Add(descriptor.Code);
                    break;
            }
        }

        if (customCodes.Count > 0)
        {
            codes["custom"] = customCodes;
        }

        schema.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        schema.Extensions[ErrorCodesExtension] = new JsonNodeExtension(codes);
    }
}
