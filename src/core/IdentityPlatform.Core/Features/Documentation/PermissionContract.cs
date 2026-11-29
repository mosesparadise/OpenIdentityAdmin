using System.Collections.Frozen;
using System.Text.Json.Nodes;

namespace IdentityPlatform.Core.Features.Documentation;

/// <summary>Projects one authoritative document for an exact current grant set without mutating the native contract.</summary>
internal static class PermissionContract
{
    internal const string Paths = "paths";
    internal const string Components = "components";
    internal const string Security = "security";
    internal const string Tags = "tags";
    private const string Required = "x-required-permission";
    private const string RequiredTogether = "x-required-permissions";
    private const string Parameters = "parameters";
    private const string TagName = "name";
    private static readonly string[] Methods = ["get", "post", "put", "patch", "delete", "options", "head", "trace"];
    private static readonly string[] Metadata = ["openapi", "info", "servers", "jsonSchemaDialect"];

    /// <summary>Copies visible operations, their path parameters and reachable components, omitting all unclassified operations.</summary>
    internal static JsonObject Create(JsonObject source, IReadOnlySet<string> grants)
    {
        var permissions = grants.ToHashSet(StringComparer.Ordinal);
        var inheritsSecurity = false;
        var paths = new JsonObject();
        var tags = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (route, item) in source[Paths]?.AsObject() ?? throw new InvalidDataException())
        {
            var path = new JsonObject();
            foreach (var (verb, operation) in item?.AsObject() ?? throw new InvalidDataException())
            {
                if (Methods.Contains(verb, StringComparer.Ordinal) && operation is JsonObject value && Requirements(value) is { } required && permissions.IsSupersetOf(required))
                {
                    inheritsSecurity |= !value.ContainsKey(Security);
                    path.Add(verb, value.DeepClone());
                    if (value[Tags] is JsonArray names)
                    {
                        tags.UnionWith(names.Select(name => name!.GetValue<string>()));
                    }
                }
            }
            if (path.Count == 0)
            {
                continue;
            }
            if (item[Parameters] is { } parameters)
            {
                path.Add(Parameters, parameters.DeepClone());
            }
            paths.Add(route, path);
        }
        var result = Metadata.Where(source.ContainsKey).ToDictionary(key => key, key => source[key]?.DeepClone());
        var document = new JsonObject(result) { [Paths] = paths };
        if (inheritsSecurity && source[Security] is { } security)
        {
            document.Add(Security, security.DeepClone());
        }
        document.Add(Components, ContractComponents.Reachable(source, document));
        if (source[Tags] is JsonArray descriptions)
        {
            document[Tags] = new JsonArray(descriptions.Where(tag => tag?[TagName] is { } name && tags.Contains(name.GetValue<string>()))
                .Select(tag => tag!.DeepClone()).ToArray());
        }
        return document;
    }

    /// <summary>Recovers only grants attested by classified operations in the trusted downstream reader document.</summary>
    internal static FrozenSet<string> VisiblePermissions(JsonObject document)
    {
        var grants = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in document[Paths]?.AsObject() ?? throw new InvalidDataException())
        {
            foreach (var (method, operation) in path.Value?.AsObject() ?? throw new InvalidDataException())
            {
                if (Methods.Contains(method, StringComparer.Ordinal))
                {
                    grants.UnionWith(operation is JsonObject value && Requirements(value) is { } required ? required : throw new InvalidDataException());
                }
            }
        }
        return grants.ToFrozenSet(StringComparer.Ordinal);
    }

    /// <summary>Reads the scalar grant and every conjunctive grant. Missing or malformed metadata has no public interpretation.</summary>
    private static HashSet<string>? Requirements(JsonObject operation)
    {
        if (operation[Required] is not JsonValue requirement || !requirement.TryGetValue<string>(out var permission) || string.IsNullOrWhiteSpace(permission))
        {
            return null;
        }
        var grants = new HashSet<string>(StringComparer.Ordinal) { permission };
        if (!operation.ContainsKey(RequiredTogether))
        {
            return grants;
        }
        if (operation[RequiredTogether] is not JsonArray { Count: > 0 } all)
        {
            return null;
        }
        foreach (var value in all)
        {
            if (value is not JsonValue scalar || !scalar.TryGetValue<string>(out var grant) || string.IsNullOrWhiteSpace(grant))
            {
                return null;
            }
            grants.Add(grant);
        }
        return grants;
    }
}
