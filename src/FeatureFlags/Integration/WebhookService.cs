#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Diagnostics;
using System.Net;
using System.Text.Json;
using FeatureFlags.Exceptions;
using FeatureFlags.Models;
using FeatureFlags.Utilities;

namespace FeatureFlags.Integration;

/// <summary>
/// Service for managing webhooks and triggering webhook deliveries.
/// Handles webhook registration, validation, and event dispatching.
/// </summary>
public interface IWebhookService
{
    Task<Webhook> RegisterWebhookAsync(string url, string description, WebhookEventType eventTypes, string? featureFlagKey, string? secret, string createdBy, CancellationToken cancellationToken = default);
    Task<Webhook?> GetWebhookAsync(int webhookId, CancellationToken cancellationToken = default);
    Task<List<Webhook>> GetActiveWebhooksAsync(WebhookEventType eventType, string? featureFlagKey = null);
    Task<List<Webhook>> GetAllActiveWebhooksAsync(CancellationToken cancellationToken = default);
    Task<bool> UpdateWebhookAsync(int webhookId, string? url, string? description, WebhookEventType? eventTypes, CancellationToken cancellationToken = default);
    Task<bool> DeleteWebhookAsync(int webhookId, CancellationToken cancellationToken = default);
    Task TriggerWebhooksAsync(WebhookEventType eventType, FeatureFlag flag, string changedBy, Dictionary<string, object?>? data = null, CancellationToken cancellationToken = default);
    Task RetryFailedDeliveriesAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Default implementation of webhook service.
/// </summary>
public sealed class WebhookService : IWebhookService {
    private readonly IWebhookRepository _webhookRepository;
    private readonly IWebhookDeliveryRepository _deliveryRepository;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<WebhookService> _logger;
    private readonly WebhookOptions _options;

    // Converts zero-based retry count to one-based attempt number for logging/display
    private const int FirstAttemptNumber = 1;

    public WebhookService(
        IWebhookRepository webhookRepository,
        IWebhookDeliveryRepository deliveryRepository,
        IHttpClientFactory httpClientFactory,
        ILogger<WebhookService> logger,
        WebhookOptions? webhookOptions = null)
    {
        _webhookRepository = webhookRepository ?? throw new ArgumentNullException(nameof(webhookRepository));
        _deliveryRepository = deliveryRepository ?? throw new ArgumentNullException(nameof(deliveryRepository));
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _options = webhookOptions ?? new WebhookOptions();
    }

    /// <summary>
    /// Returns true when the URL's host is a blocked target under the current options.
    /// </summary>
    private bool IsBlockedTarget(string url) =>
        !_options.AllowPrivateNetworkTargets
        && Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && WebhookValidation.IsBlockedHost(uri.Host);

    /// <summary>
    /// Registers a new webhook with the provided configuration.
    /// </summary>
    /// <param name="url">The destination URL for the webhook delivery.</param>
    /// <param name="description">A human-readable description of the webhook.</param>
    /// <param name="eventTypes">The event types that should trigger this webhook.</param>
    /// <param name="featureFlagKey">The optional feature flag key the webhook is scoped to.</param>
    /// <param name="secret">The optional secret used to sign webhook payloads.</param>
    /// <param name="createdBy">The identifier of the user creating the webhook.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The newly created webhook.</returns>
    public async Task<Webhook> RegisterWebhookAsync(string url, string description, WebhookEventType eventTypes, string? featureFlagKey, string? secret, string createdBy, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("URL cannot be empty", nameof(url));

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("URL must be a valid absolute HTTP or HTTPS address", nameof(url));

        if (IsBlockedTarget(url))
            throw new ArgumentException(WebhookValidation.BlockedTargetMessage, nameof(url));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description cannot be empty", nameof(description));

        if (string.IsNullOrWhiteSpace(createdBy))
            throw new ArgumentException("CreatedBy cannot be empty", nameof(createdBy));

        var webhook = new Webhook
        {
            Url = url,
            Description = description,
            EventTypes = eventTypes,
            FeatureFlagKey = featureFlagKey,
            Secret = secret,
            CreatedBy = createdBy,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        if (!webhook.IsValid())
        {
            throw new WebhookValidationException("Invalid webhook configuration");
        }

        try
        {
            return await _webhookRepository.CreateAsync(webhook);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to register webhook for URL {Url}", url);
            throw new FeatureFlagDataException("Failed to register webhook", ex);
        }
    }

    /// <summary>
    /// Retrieves a webhook by its identifier.
    /// </summary>
    /// <param name="webhookId">The identifier of the webhook.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The webhook if found; otherwise, <c>null</c>.</returns>
    public async Task<Webhook?> GetWebhookAsync(int webhookId, CancellationToken cancellationToken = default)
    {
        return await _webhookRepository.GetByIdAsync(webhookId);
    }

    /// <summary>
    /// Retrieves all active webhooks.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>A list of all active webhooks.</returns>
    public Task<List<Webhook>> GetAllActiveWebhooksAsync(CancellationToken cancellationToken = default)
    {
        return _webhookRepository.GetActiveAsync();
    }

    /// <summary>
    /// Retrieves the active webhooks that should trigger for the given event type and feature flag key.
    /// </summary>
    /// <param name="eventType">The event type to filter webhooks by.</param>
    /// <param name="featureFlagKey">The optional feature flag key to filter webhooks by.</param>
    /// <returns>A list of matching active webhooks.</returns>
    public async Task<List<Webhook>> GetActiveWebhooksAsync(WebhookEventType eventType, string? featureFlagKey = null)
    {
        var webhooks = await _webhookRepository.GetActiveAsync();
        return webhooks.Where(w => w.ShouldTrigger(eventType) && (string.IsNullOrEmpty(w.FeatureFlagKey) || w.FeatureFlagKey == featureFlagKey)).ToList();
    }

    /// <summary>
    /// Updates the configurable properties of an existing webhook.
    /// </summary>
    /// <param name="webhookId">The identifier of the webhook to update.</param>
    /// <param name="url">The optional new destination URL.</param>
    /// <param name="description">The optional new description.</param>
    /// <param name="eventTypes">The optional new event types.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns><c>true</c> if the webhook was updated; otherwise, <c>false</c>.</returns>
    public async Task<bool> UpdateWebhookAsync(int webhookId, string? url, string? description, WebhookEventType? eventTypes, CancellationToken cancellationToken = default)
    {
        var webhook = await _webhookRepository.GetByIdAsync(webhookId);
        if (webhook is null)
        {
            return false;
        }

        if (!string.IsNullOrEmpty(url))
        {
            if (IsBlockedTarget(url))
            {
                return false;
            }

            webhook.Url = url;
        }

        if (!string.IsNullOrEmpty(description))
        {
            webhook.Description = description;
        }

        if (eventTypes.HasValue)
        {
            webhook.EventTypes = eventTypes.Value;
        }

        webhook.UpdatedAt = DateTime.UtcNow;

        if (!webhook.IsValid())
        {
            return false;
        }

        return await _webhookRepository.UpdateAsync(webhook);
    }

    /// <summary>
    /// Deletes a webhook by its identifier.
    /// </summary>
    /// <param name="webhookId">The identifier of the webhook to delete.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns><c>true</c> if the webhook was deleted; otherwise, <c>false</c>.</returns>
    public async Task<bool> DeleteWebhookAsync(int webhookId, CancellationToken cancellationToken = default)
    {
        return await _webhookRepository.DeleteAsync(webhookId);
    }

    /// <summary>
    /// Triggers delivery of an event to all matching active webhooks.
    /// </summary>
    /// <param name="eventType">The event type that occurred.</param>
    /// <param name="flag">The feature flag associated with the event.</param>
    /// <param name="changedBy">The identifier of the user who triggered the change.</param>
    /// <param name="data">Optional additional data to include in the payload.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    public async Task TriggerWebhooksAsync(WebhookEventType eventType, FeatureFlag flag, string changedBy, Dictionary<string, object?>? data = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(changedBy);

        var webhooks = await GetActiveWebhooksAsync(eventType, flag.Key);

        if (!webhooks.Any())
        {
            return;
        }

        var payload = WebhookPayload.FromFeatureFlagEvent(eventType.ToString(), flag, changedBy, data);
        var payloadJson = JsonSerializer.Serialize(payload);

        foreach (var webhook in webhooks)
        {
            _ = Task.Run(async () => await SendWebhookAsync(webhook, payloadJson, eventType: eventType.ToString()));
        }
    }

    /// <summary>
    /// Retries delivery of all webhook deliveries that are pending a retry.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    public async Task RetryFailedDeliveriesAsync(CancellationToken cancellationToken = default)
    {
        var failedDeliveries = await _deliveryRepository.GetPendingRetriesAsync();

        foreach (var delivery in failedDeliveries)
        {
            var webhook = await _webhookRepository.GetByIdAsync(delivery.WebhookId);
            if (webhook is not null && webhook.IsActive)
            {
                _ = Task.Run(async () => await SendWebhookAsync(webhook, delivery.Payload, delivery));
            }
        }
    }

    private async Task SendWebhookAsync(Webhook webhook, string payload, WebhookDelivery? existingDelivery = null, string? eventType = null)
    {
        if (webhook is null)
            throw new ArgumentNullException(nameof(webhook));

        if (string.IsNullOrWhiteSpace(webhook.Url))
            throw new ArgumentException("Webhook URL cannot be empty", nameof(webhook));

        var delivery = existingDelivery ?? new WebhookDelivery
        {
            WebhookId = webhook.Id,
            Payload = payload,
            TriggeredAt = DateTime.UtcNow
        };
        var attemptNumber = delivery.RetryCount + FirstAttemptNumber;
        var stopwatch = Stopwatch.StartNew();
        using var scope = _logger.BeginScope(new Dictionary<string, object?>
        {
            ["WebhookId"] = webhook.Id,
            ["EventType"] = eventType ?? GetEventType(payload)
        });

        var client = _httpClientFactory.CreateWebhookClient();

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, webhook.Url)
            {
                Content = new StringContent(payload, System.Text.Encoding.UTF8, "application/json")
            };

            // Add Authorization header if provided - use TryAddWithoutValidation to accept custom schemes
            if (!string.IsNullOrEmpty(webhook.AuthorizationHeader))
            {
                if (!request.Headers.TryAddWithoutValidation("Authorization", webhook.AuthorizationHeader))
                {
                    throw new FormatException($"Invalid Authorization header value: {webhook.AuthorizationHeader}");
                }
            }

            // Add HMAC signature if secret is provided
            if (!string.IsNullOrEmpty(webhook.Secret))
            {
                var signature = HashingUtilities.ComputeHmacSha256(payload, webhook.Secret);
                if (!request.Headers.TryAddWithoutValidation("X-Hub-Signature-256", $"sha256={signature}"))
                {
                    throw new FormatException($"Invalid X-Hub-Signature-256 header value: sha256={signature}");
                }
            }

            using var response = await client.SendAsync(request);

            if (response.IsSuccessStatusCode)
            {
                var responseBody = await response.Content.ReadAsStringAsync();
                delivery.MarkSuccessful((int)response.StatusCode, responseBody);
                webhook.SuccessCount++;
                webhook.LastTriggeredAt = DateTime.UtcNow;

                stopwatch.Stop();
                _logger.LogDebug(
                    "Webhook delivery succeeded for {WebhookId} to {Url} with status {StatusCode} in {ElapsedMs} ms on attempt {AttemptNumber}",
                    webhook.Id, webhook.Url, (int)response.StatusCode, stopwatch.ElapsedMilliseconds, attemptNumber);
            }
            else
            {
                var errorMsg = $"HTTP {response.StatusCode}";
                delivery.MarkFailed(errorMsg, webhook.MaxRetries, webhook.RetryDelaySeconds);
                webhook.FailureCount++;

                stopwatch.Stop();
                LogFailedAttempt(
                    new HttpRequestException(errorMsg, null, response.StatusCode), webhook, delivery,
                    (int)response.StatusCode, stopwatch.ElapsedMilliseconds, attemptNumber);
            }
        }
        catch (HttpRequestException ex)
        {
            var errorMsg = ex.StatusCode.HasValue ? $"HTTP {(int)ex.StatusCode}" : ex.Message;
            delivery.MarkFailed(errorMsg, webhook.MaxRetries, webhook.RetryDelaySeconds);
            webhook.FailureCount++;

            stopwatch.Stop();
            LogFailedAttempt(ex, webhook, delivery, (int?)ex.StatusCode, stopwatch.ElapsedMilliseconds, attemptNumber);
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
        {
            delivery.MarkFailed("Request timeout", webhook.MaxRetries, webhook.RetryDelaySeconds);
            webhook.FailureCount++;

            stopwatch.Stop();
            LogFailedAttempt(ex, webhook, delivery, null, stopwatch.ElapsedMilliseconds, attemptNumber);
        }
        catch (TimeoutException ex)
        {
            delivery.MarkFailed("Request timeout", webhook.MaxRetries, webhook.RetryDelaySeconds);
            webhook.FailureCount++;

            stopwatch.Stop();
            LogFailedAttempt(ex, webhook, delivery, null, stopwatch.ElapsedMilliseconds, attemptNumber);
        }
        catch (WebhookCircuitOpenException ex)
        {
            delivery.MarkFailed(ex.Message, webhook.MaxRetries, webhook.RetryDelaySeconds);
            webhook.FailureCount++;

            stopwatch.Stop();
            LogFailedAttempt(ex, webhook, delivery, null, stopwatch.ElapsedMilliseconds, attemptNumber);
        }
        catch (FormatException ex)
        {
            // Header format errors (e.g., invalid Authorization scheme) are treated as failed delivery
            delivery.MarkFailed($"Header format error: {ex.Message}", webhook.MaxRetries, webhook.RetryDelaySeconds);
            webhook.FailureCount++;

            stopwatch.Stop();
            LogFailedAttempt(ex, webhook, delivery, null, stopwatch.ElapsedMilliseconds, attemptNumber);
        }
        catch (Exception ex) when (ex is not FeatureFlagException)
        {
            delivery.MarkFailed(ex.Message, webhook.MaxRetries, webhook.RetryDelaySeconds);
            webhook.FailureCount++;

            stopwatch.Stop();
            LogFailedAttempt(ex, webhook, delivery, null, stopwatch.ElapsedMilliseconds, attemptNumber);
        }

        try
        {
            await _deliveryRepository.CreateAsync(delivery);
            await _webhookRepository.UpdateAsync(webhook);
        }
        catch (Exception ex) when (ex is not FeatureFlagException)
        {
            _logger.LogError(ex, "Failed to save webhook delivery record for webhook {WebhookId}", webhook.Id);
            throw new FeatureFlagDataException("Failed to save webhook delivery record", ex);
        }
    }

    private void LogFailedAttempt(Exception exception, Webhook webhook, WebhookDelivery delivery, int? statusCode, long elapsedMs, int attemptNumber)
    {
        const string message = "Webhook delivery failed for {WebhookId} to {Url} with status {StatusCode} in {ElapsedMs} ms on attempt {AttemptNumber}";

        if (delivery.NextRetryAt.HasValue)
        {
            _logger.LogWarning(exception, message, webhook.Id, webhook.Url, statusCode, elapsedMs, attemptNumber);
        }
        else
        {
            _logger.LogError(exception, message, webhook.Id, webhook.Url, statusCode, elapsedMs, attemptNumber);
        }
    }

    private static string GetEventType(string payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            return document.RootElement.TryGetProperty(nameof(WebhookPayload.EventType), out var eventType)
                ? eventType.GetString() ?? "Unknown"
                : "Unknown";
        }
        catch (JsonException)
        {
            return "Unknown";
        }
    }
}

/// <summary>
/// Repository interface for webhook operations.
/// </summary>
public interface IWebhookRepository
{
    Task<Webhook> CreateAsync(Webhook webhook);
    Task<Webhook?> GetByIdAsync(int id);
    Task<List<Webhook>> GetActiveAsync();
    Task<bool> UpdateAsync(Webhook webhook);
    Task<bool> DeleteAsync(int id);
}

/// <summary>
/// Repository interface for webhook delivery tracking.
/// </summary>
public interface IWebhookDeliveryRepository
{
    Task<WebhookDelivery> CreateAsync(WebhookDelivery delivery);
    Task<List<WebhookDelivery>> GetPendingRetriesAsync();
}
