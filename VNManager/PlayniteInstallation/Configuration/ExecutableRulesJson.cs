using System.Text.Json.Nodes;

namespace VnManager.PlayniteInstallation.Configuration;

internal static class ExecutableRulesJson
{
    private const string ListSeparator = ", ";

    public static void Read(PluginConfigurationValues values, JsonNode node)
    {
        values.ExecutableRules.Clear();
        foreach (var item in node.AsArray())
        {
            if (item is not null) values.ExecutableRules.Add(ReadRule(item.AsObject()));
        }
    }

    /// <summary>Rules that keep their name also keep the properties that are not edited on the screen.</summary>
    public static JsonNode Write(PluginConfigurationValues values, JsonNode? current)
    {
        var existing = (current as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        var rules = new JsonArray();
        foreach (var rule in values.ExecutableRules)
        {
            var match = existing.FirstOrDefault(item => string.Equals(ReadRule(item).Name, rule.Name.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match is not null) existing.Remove(match);
            rules.Add((JsonNode)WriteRule(rule, match));
        }

        return rules;
    }

    public static bool HasSameRules(PluginConfigurationValues original, PluginConfigurationValues edited) =>
        original.ExecutableRules.Count == edited.ExecutableRules.Count
        && original.ExecutableRules.Zip(edited.ExecutableRules, (first, second) => first.HasSameValues(second)).All(isSame => isSame);

    private static ExecutableRuleValues ReadRule(JsonObject json) => new()
    {
        Name = json.Find("name")?.GetValue<string>() ?? string.Empty,
        TimeoutSeconds = json.Find("timeout") is { } timeout ? ConfigurationField.FromNumber(timeout) : string.Empty,
        CleanupProcesses = json.Find("cleanupProcesses") is { } processes ? ConfigurationField.FromArray(processes, ListSeparator) : string.Empty,
        CleanupServices = json.Find("cleanupServices") is { } services ? ConfigurationField.FromArray(services, ListSeparator) : string.Empty
    };

    private static JsonObject WriteRule(ExecutableRuleValues rule, JsonObject? existing)
    {
        var json = (JsonObject?)existing?.DeepClone() ?? [];
        json.Replace("name", JsonValue.Create(rule.Name.Trim()));
        if (string.IsNullOrWhiteSpace(rule.TimeoutSeconds))
        {
            json.Delete("timeout");
        }
        else
        {
            json.Replace("timeout", ConfigurationField.ToNumber(rule.TimeoutSeconds));
        }

        json.Replace("cleanupProcesses", ConfigurationField.ToArray(rule.CleanupProcesses, ','));
        json.Replace("cleanupServices", ConfigurationField.ToArray(rule.CleanupServices, ','));
        return json;
    }
}

/// <summary>The supervisor and the installer ignore the case of property names, except in settings.json.</summary>
internal static class JsonObjectExtensions
{
    public static JsonNode? Find(this JsonObject json, string property, bool matchCase = false) =>
        json.FindName(property, matchCase) is { } name ? json[name] : null;

    public static void Replace(this JsonObject json, string property, JsonNode? value, bool matchCase = false) =>
        json[json.FindName(property, matchCase) ?? property] = value;

    public static void Delete(this JsonObject json, string property)
    {
        if (json.FindName(property, matchCase: false) is { } name) json.Remove(name);
    }

    private static string? FindName(this JsonObject json, string property, bool matchCase) => json
        .Select(item => item.Key)
        .FirstOrDefault(name => string.Equals(name, property, matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase));
}
