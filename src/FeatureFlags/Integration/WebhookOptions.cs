#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace FeatureFlags.Integration;

/// <summary>
/// Configuration for outbound webhook targets. Bound from the "Webhooks" configuration section.
/// </summary>
public sealed class WebhookOptions
{
    /// <summary>
    /// When <c>false</c> (default), webhook URLs and resolved connection addresses that point at loopback,
    /// link-local, private, unspecified or multicast addresses, or at <c>localhost</c> names, are rejected.
    /// Set to <c>true</c> only when webhooks must reach internal services; this re-enables SSRF exposure.
    /// </summary>
    public bool AllowPrivateNetworkTargets { get; set; } = false;
}
