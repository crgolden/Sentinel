namespace Sentinel.Listeners;

using System.Text.RegularExpressions;

public static partial class ListenerCatalog
{
    public const string OrchestratorTargetId = "sentinel";

    private const string ListenerIdPattern = "^[a-z][a-z0-9-]{0,31}$";

    private const int MostPerId = 1;

    private const int MostMasterBridges = 1;

    public static IReadOnlyList<ListenerDefinition> Validate(IReadOnlyList<ListenerDefinition> definitions)
    {
        foreach (var definition in definitions)
        {
            if (!IdPattern().IsMatch(definition.Id) || string.Equals(definition.Id, OrchestratorTargetId, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Invalid listener id '{definition.Id}'.");
            }

            if (!definition.BaseAddress.IsAbsoluteUri || !string.Equals(definition.BaseAddress.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Listener '{definition.Id}' must have an absolute https base address.");
            }
        }

        var duplicate = definitions.GroupBy(definition => definition.Id, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > MostPerId);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"Listener id '{duplicate.Key}' is configured more than once.");
        }

        if (definitions.Count(definition => definition.Kind == ListenerKind.Master) > MostMasterBridges)
        {
            throw new InvalidOperationException("At most one listener may be the master bridge.");
        }

        return definitions;
    }

    [GeneratedRegex(ListenerIdPattern, RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();
}
