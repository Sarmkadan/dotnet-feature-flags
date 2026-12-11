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
    /// Checks if the provided ETag matches any of the values in the If-None-Match header.
    /// </summary>
    /// <param name="ifNoneMatch">The If-None-Match header value.</param>
    /// <param name="etag">The ETag value to compare.</param>
    /// <returns>True if the ETag matches any of the values in the If-None-Match header, false otherwise.</returns>
    public static bool MatchesIfNoneMatch(string ifNoneMatch, string etag)
    {
        if (string.IsNullOrEmpty(ifNoneMatch))
            return false;

        var tags = ifNoneMatch.Split(',').Select(t => t.Trim()).ToList();

        if (tags.Contains("*"))
            return true;

        foreach (var tag in tags)
        {
            if (tag.StartsWith("W/") && tag.Substring(2) == etag)
                return true;

            if (tag == etag)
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
