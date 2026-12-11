#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Text.RegularExpressions;

namespace FeatureFlags.Utilities;

/// <summary>
/// Helpers for emitting and matching HTTP entity tags (RFC 9110, section 8.8.3).
/// </summary>
public static class ETagUtilities
{
    private static readonly Regex EntityTagPattern = new("(?:W/)?\"([^\"]*)\"", RegexOptions.Compiled);

    /// <summary>
    /// Wraps an opaque tag in double quotes so it can be sent as an ETag header value.
    /// </summary>
    /// <param name="opaqueTag">The unquoted tag. Must not contain double quotes.</param>
    /// <returns>The quoted entity tag, for example <c>"9e107d9d"</c>.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="opaqueTag"/> is null, empty or contains a double quote.</exception>
    public static string ToQuoted(string opaqueTag)
    {
        ArgumentException.ThrowIfNullOrEmpty(opaqueTag);

        if (opaqueTag.Contains('"'))
            throw new ArgumentException("Opaque ETag value must not contain double quotes.", nameof(opaqueTag));

        return $"\"{opaqueTag}\"";
    }

    /// <summary>
    /// Evaluates an If-None-Match header against a current entity tag using weak comparison.
    /// </summary>
    /// <param name="ifNoneMatch">The header value. May be null or empty (no match), <c>*</c> (matches any current tag),
    /// a single entity tag such as <c>"abc"</c> or <c>W/"abc"</c>, or a comma-separated list of them.
    /// Unquoted tokens are ignored.</param>
    /// <param name="currentEtag">The current quoted entity tag, as produced by <see cref="ToQuoted"/>.</param>
    /// <returns>True when the header is <c>*</c> or lists a tag whose opaque value equals the current one,
    /// ignoring any <c>W/</c> prefix; otherwise false.</returns>
    public static bool MatchesIfNoneMatch(string? ifNoneMatch, string currentEtag)
    {
        if (string.IsNullOrWhiteSpace(ifNoneMatch))
            return false;

        if (ifNoneMatch.Trim() == "*")
            return true;

        var current = EntityTagPattern.Match(currentEtag);
        if (!current.Success)
            return false;

        var currentOpaque = current.Groups[1].Value;
        foreach (Match candidate in EntityTagPattern.Matches(ifNoneMatch))
        {
            if (candidate.Groups[1].Value == currentOpaque)
                return true;
        }

        return false;
    }
}
