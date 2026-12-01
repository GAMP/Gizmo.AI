namespace Gizmo.AI;

internal sealed record ChatConnectionConfiguration(string ApiKey, IReadOnlyList<string> ModelIds)
{
    internal static ChatConnectionConfiguration Parse(string? apiKey, string? models)
    {
        apiKey = apiKey?.Trim();
        if (string.IsNullOrEmpty(apiKey))
        {
            throw new InvalidOperationException("Gizmo.AI connection configuration field 'apiKey' is missing.");
        }

        var modelIds = (models ?? string.Empty)
            .Split(',', StringSplitOptions.TrimEntries)
            .ToArray();

        if (modelIds.Length == 0 || modelIds.Any(string.IsNullOrEmpty) || modelIds.Distinct(StringComparer.Ordinal).Count() != modelIds.Length)
        {
            throw new InvalidOperationException("Gizmo.AI connection configuration field 'models' must list unique, non-empty model ids.");
        }

        return new ChatConnectionConfiguration(apiKey, modelIds);
    }
}
