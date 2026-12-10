#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using FeatureFlags.Utilities;

namespace FeatureFlags.Middleware;

/// <summary>
/// API key authentication middleware that validates incoming requests contain valid API keys.
/// Supports both header-based (X-API-Key) and query parameter-based API keys for flexibility.
/// Designed to work with simple API key validation and can be extended for OAuth2/JWT.
/// </summary>
public sealed class AuthenticationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly AuthenticationOptions _options;

    public AuthenticationMiddleware(RequestDelegate next, AuthenticationOptions options)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Skip authentication for swagger and health check endpoints
        if (IsPublicEndpoint(context.Request.Path))
        {
            await _next(context);
            return;
        }

        // No keys configured: reject when a key is required, otherwise pass through unauthenticated
        if (_options.ValidApiKeys.Count == 0)
        {
            if (_options.RequireApiKey)
            {
                context.Response.StatusCode = 401;
                await context.Response.WriteAsJsonAsync(new { error = "Unauthorized: Invalid or missing API key" }, context.RequestAborted);
                return;
            }

            await _next(context);
            return;
        }

        var apiKey = ExtractApiKey(context.Request);

        if (string.IsNullOrEmpty(apiKey) || !ValidateApiKey(apiKey))
        {
            context.Response.StatusCode = 401;
            await context.Response.WriteAsJsonAsync(new { error = "Unauthorized: Invalid or missing API key" }, context.RequestAborted);
            return;
        }

        // Set up user principal from API key; the identifier is a truncated hash so the secret never appears in claims
        var keyId = HashingUtilities.ComputeSha256(apiKey)[..12];
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, keyId),
            new Claim(ClaimTypes.Name, "API Client")
        };

        var identity = new ClaimsIdentity(claims, "ApiKey");
        var principal = new ClaimsPrincipal(identity);

        context.User = principal;

        await _next(context);
    }

    private bool IsPublicEndpoint(PathString path)
    {
        var publicPaths = new[] { "/swagger", "/health", "/metrics" };
        return publicPaths.Any(p => path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase));
    }

    private string? ExtractApiKey(HttpRequest request)
    {
        // Try header first
        if (request.Headers.TryGetValue("X-API-Key", out var headerValue))
        {
            return headerValue.ToString();
        }

        // Query string fallback is opt-in: URLs with secrets end up in access logs
        if (!_options.AllowQueryStringApiKey)
        {
            return null;
        }

        request.Query.TryGetValue("api_key", out var queryValue);
        return queryValue.ToString();
    }

    private bool ValidateApiKey(string apiKey)
    {
        // Compare every configured key without early exit so timing does not reveal which key (or how much) matched
        var candidate = Encoding.UTF8.GetBytes(apiKey);
        var matched = false;

        foreach (var validKey in _options.ValidApiKeys)
        {
            if (string.IsNullOrEmpty(validKey))
            {
                continue;
            }

            var expected = Encoding.UTF8.GetBytes(validKey);
            matched |= CryptographicOperations.FixedTimeEquals(candidate, expected);
        }

        return matched;
    }
}

/// <summary>
/// Configuration options for API key authentication.
/// </summary>
public sealed class AuthenticationOptions
{
    public List<string> ValidApiKeys { get; set; } = new();
    public bool RequireApiKey { get; set; } = true;

    /// <summary>
    /// When true, the <c>api_key</c> query string parameter is accepted if the <c>X-API-Key</c> header is absent.
    /// Query strings are written to access logs, so leave this false and send keys in the header.
    /// </summary>
    public bool AllowQueryStringApiKey { get; set; } = false;
}
