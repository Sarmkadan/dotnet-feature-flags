#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Net;
using System.Net.Sockets;

namespace FeatureFlags.Integration;

/// <summary>
/// Provides validation helpers for <see cref="Webhook"/> instances.
/// </summary>
public static class WebhookValidation
{
    /// <summary>
    /// Validates a webhook instance and returns a list of human-readable validation problems.
    /// </summary>
    /// <param name="value">The webhook to validate.</param>
    /// <returns>An immutable list of validation problems; empty if the webhook is valid.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="value"/> is null.</exception>
    /// <remarks>Uses default <see cref="WebhookOptions"/>, so private and loopback targets are reported as problems.</remarks>
    public static IReadOnlyList<string> Validate(this Webhook value) => Validate(value, new WebhookOptions());

    /// <summary>
    /// Validates a webhook instance against the supplied options and returns a list of human-readable validation problems.
    /// </summary>
    /// <param name="value">The webhook to validate.</param>
    /// <param name="options">The webhook options; <see cref="WebhookOptions.AllowPrivateNetworkTargets"/> controls whether private and loopback targets are accepted.</param>
    /// <returns>An immutable list of validation problems; empty if the webhook is valid.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="value"/> or <paramref name="options"/> is null.</exception>
    public static IReadOnlyList<string> Validate(this Webhook value, WebhookOptions options)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(options);

        var problems = new List<string>();

        // Validate Url
        if (string.IsNullOrWhiteSpace(value.Url))
        {
            problems.Add("Url cannot be null or whitespace.");
        }
        else if (!Uri.TryCreate(value.Url, UriKind.Absolute, out var uri))
        {
            problems.Add("Url must be a valid absolute URI.");
        }
        else if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            problems.Add("Url must be a valid absolute HTTP or HTTPS URI.");
        }
        else if (!options.AllowPrivateNetworkTargets && IsBlockedHost(uri.Host))
        {
            problems.Add(BlockedTargetMessage);
        }

        // Validate Description
        if (string.IsNullOrWhiteSpace(value.Description))
        {
            problems.Add("Description cannot be null or whitespace.");
        }

        // Validate CreatedBy
        if (string.IsNullOrWhiteSpace(value.CreatedBy))
        {
            problems.Add("CreatedBy cannot be null or whitespace.");
        }

        // Validate MaxRetries
        if (value.MaxRetries < 0)
        {
            problems.Add("MaxRetries cannot be negative.");
        }

        // Validate RetryDelaySeconds
        if (value.RetryDelaySeconds < 0)
        {
            problems.Add("RetryDelaySeconds cannot be negative.");
        }

        // Validate CreatedAt
        if (value.CreatedAt == default)
        {
            problems.Add("CreatedAt cannot be default(DateTime).");
        }

        // Validate UpdatedAt
        if (value.UpdatedAt == default)
        {
            problems.Add("UpdatedAt cannot be default(DateTime).");
        }
        else if (value.UpdatedAt < value.CreatedAt)
        {
            problems.Add("UpdatedAt cannot be earlier than CreatedAt.");
        }

        // Validate LastTriggeredAt
        if (value.LastTriggeredAt is { } lastTriggered && lastTriggered == default)
        {
            problems.Add("LastTriggeredAt cannot be default(DateTime) if set.");
        }
        else if (value.LastTriggeredAt.HasValue && value.LastTriggeredAt.Value < value.CreatedAt)
        {
            problems.Add("LastTriggeredAt cannot be earlier than CreatedAt.");
        }

        // Validate FeatureFlagKey if set
        if (!string.IsNullOrWhiteSpace(value.FeatureFlagKey) &&
            string.IsNullOrWhiteSpace(value.FeatureFlagKey.Trim()))
        {
            problems.Add("FeatureFlagKey cannot be whitespace if set.");
        }

        // Validate AuthorizationHeader if set
        if (!string.IsNullOrWhiteSpace(value.AuthorizationHeader) &&
            string.IsNullOrWhiteSpace(value.AuthorizationHeader.Trim()))
        {
            problems.Add("AuthorizationHeader cannot be whitespace if set.");
        }

        // Validate Secret if set
        if (!string.IsNullOrWhiteSpace(value.Secret) &&
            string.IsNullOrWhiteSpace(value.Secret.Trim()))
        {
            problems.Add("Secret cannot be whitespace if set.");
        }

        return problems.AsReadOnly();
    }

    /// <summary>
    /// Determines whether a webhook instance is valid.
    /// </summary>
    /// <param name="value">The webhook to check.</param>
    /// <returns>True if the webhook is valid; otherwise, false.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="value"/> is null.</exception>
    public static bool IsValid(this Webhook value) => value.Validate().Count == 0;

    /// <summary>
    /// Ensures that a webhook instance is valid, throwing an <see cref="ArgumentException"/>
    /// with a detailed message if validation fails.
    /// </summary>
    /// <param name="value">The webhook to validate.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="value"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown if the webhook is invalid, with a detailed message.</exception>
    public static void EnsureValid(this Webhook value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var problems = value.Validate();

        if (problems.Count > 0)
        {
            throw new ArgumentException(
            $"Webhook validation failed:{Environment.NewLine}- {string.Join($"{Environment.NewLine}- ", problems)}");
        }
    }

    /// <summary>
    /// Problem text reported when a webhook URL targets a blocked host.
    /// </summary>
    internal const string BlockedTargetMessage =
        "Url must not target localhost or loopback, link-local, private, unspecified or multicast addresses.";

    /// <summary>
    /// Determines whether a URL host (a DNS name or an IP literal) names a blocked target.
    /// </summary>
    /// <param name="host">The host component of a URI, with or without IPv6 brackets.</param>
    /// <returns>True for <c>localhost</c>, <c>*.localhost</c>, empty hosts, and IP literals that <see cref="IsBlockedAddress"/> rejects; otherwise false.</returns>
    internal static bool IsBlockedHost(string host)
    {
        var name = host.Trim('[', ']').TrimEnd('.');

        if (name.Length == 0 ||
            string.Equals(name, "localhost", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return IPAddress.TryParse(name, out var address) && IsBlockedAddress(address);
    }

    /// <summary>
    /// Determines whether an IP address falls in a range that webhooks must not reach by default.
    /// IPv4-mapped IPv6 addresses are checked as their embedded IPv4 address.
    /// </summary>
    /// <param name="address">The address to check.</param>
    /// <returns>
    /// True for 0.0.0.0/8, 127/8, 169.254/16, 10/8, 172.16/12, 192.168/16, 224/4 and above (multicast, reserved, broadcast),
    /// and for IPv6 <c>::</c>, <c>::1</c>, fe80::/10, fc00::/7 and ff00::/8; also true for any other address family.
    /// </returns>
    internal static bool IsBlockedAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        Span<byte> bytes = stackalloc byte[16];

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            address.TryWriteBytes(bytes, out _);
            var first = bytes[0];
            var second = bytes[1];

            return first == 0
                || first == 127
                || (first == 169 && second == 254)
                || first == 10
                || (first == 172 && (second & 0xF0) == 0x10)
                || (first == 192 && second == 168)
                || first >= 224;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            address.TryWriteBytes(bytes, out _);

            var leadingZeros = true;
            for (var i = 0; i < 15; i++)
            {
                if (bytes[i] != 0)
                {
                    leadingZeros = false;
                    break;
                }
            }

            if (leadingZeros && (bytes[15] == 0 || bytes[15] == 1))
            {
                return true; // :: and ::1
            }

            return (bytes[0] == 0xFE && (bytes[1] & 0xC0) == 0x80) // fe80::/10 link-local
                || (bytes[0] & 0xFE) == 0xFC                       // fc00::/7 unique local
                || bytes[0] == 0xFF;                               // ff00::/8 multicast
        }

        return true;
    }
}
