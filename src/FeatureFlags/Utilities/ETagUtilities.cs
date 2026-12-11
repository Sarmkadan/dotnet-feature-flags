#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using FeatureFlags.Models;

namespace FeatureFlags.Utilities;

/// <summary>
/// Provides utility methods for handling ETag values.
/// </summary>
public static class ETagUtilities
{
    /// <summary>
    /// Converts a string to a quoted ETag value.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    /// <returns>The quoted ETag value.</returns>
    public static string ToQuoted(string value)
    {
        return $"\"{value}\"";
    }

    /// <summary>
    /// Parses the If-None-Match header according to RFC 9110.
    /// Supports: quoted ETags, weak comparison (W/), comma-separated lists, and the "*" wildcard.
    /// </summary>
    /// <param name="ifNoneMatch">The If-None-Match header value.</param>
    /// <returns>A list of normalized (quoted) ETag values found in the header.</returns>
    public static List<string> ParseIfNoneMatch(string ifNoneMatch)
    {
        if (string.IsNullOrEmpty(ifNoneMatch))
            return new List<string>();

        var tags = ifNoneMatch.Split(',').Select(t => t.Trim()).ToList();
        var etags = new List<string>();

        foreach (var tag in tags)
        {
            // Handle the "*" wildcard - matches any current representation
            if (tag == "*")
            {
                etags.Add("*");
                continue;
            }

            // Handle weak comparison: W/"etag-value" or W/etag-value
            if (tag.StartsWith("W/"))
            {
                var inner = tag.Substring(2).Trim();
                // If inner is quoted, extract the value; otherwise use as-is
                if (inner.StartsWith("\"") && inner.EndsWith("\"") && inner.Length >= 2)
                {
                    etags.Add(inner); // Already quoted
                }
                else
                {
                    etags.Add($"\"{inner}\"");
                }
                continue;
            }

            // Handle strong quoted ETag: "etag-value"
            if (tag.StartsWith("\"") && tag.EndsWith("\"") && tag.Length >= 2)
            {
                etags.Add(tag);
                continue;
            }

            // Handle unquoted ETag tag
            etags.Add($"\"{tag}\"");
        }

        return etags;
    }

    /// <summary>
    /// Checks if the provided ETag matches any of the values in the If-None-Match header.
    /// </summary>
    /// <param name="ifNoneMatch">The If-None-Match header value.</param>
    /// <param name="etag">The ETag value to compare (already quoted, e.g. "\"abc123\"").</param>
    /// <returns>True if the ETag matches any of the values in the If-None-Match header, false otherwise.</returns>
    public static bool MatchesIfNoneMatch(string ifNoneMatch, string etag)
    {
        var parsedEtags = ParseIfNoneMatch(ifNoneMatch);

        foreach (var parsed in parsedEtags)
        {
            // Handle "*" wildcard - matches any current representation
            if (parsed == "*")
                return true;

            // Compare the normalized ETag values
            if (string.Equals(parsed, etag, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Computes an ETag for a collection of feature flags.
    /// </summary>
    /// <param name="featureFlags">The collection of feature flags.</param>
    /// <returns>The computed ETag.</returns>
    public static string ComputeETag(IEnumerable<FeatureFlag> featureFlags)
    {
        var sb = new StringBuilder();

        foreach (var flag in featureFlags.OrderBy(f => f.Key))
        {
            sb.Append(flag.Key);
            sb.Append(flag.IsEnabled);
            sb.Append(flag.RolloutType);
            sb.Append(flag.PercentageRollout);
            sb.Append(flag.UpdatedAt);

            if (flag.Rules != null)
            {
                foreach (var rule in flag.Rules.OrderBy(r => r.Id))
                {
                    sb.Append(rule.Id);
                    sb.Append(rule.Priority);
                    sb.Append(rule.IsActive);
                    sb.Append(rule.ConditionLogic);
                    sb.Append(rule.UpdatedAt);

                    if (rule.Conditions != null)
                    {
                        foreach (var condition in rule.Conditions.OrderBy(c => c.Id))
                        {
                            sb.Append(condition.Id);
                            sb.Append(condition.AttributeName);
                            sb.Append(condition.Operator);
                            sb.Append(condition.ExpectedValue);
                            sb.Append(condition.IsActive);
                            sb.Append(condition.CreatedAt);
                        }
                    }
                }
            }
        }

        using var md5 = MD5.Create();
        var hashBytes = md5.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
        return BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();
    }
}
