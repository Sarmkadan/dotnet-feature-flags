#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Net;
using System.Net.Http;
using System.Text;
using FeatureFlags.Integration;
using FeatureFlags.Models;
using FeatureFlags.Utilities;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Moq.Protected;
using Xunit;

namespace FeatureFlags.Tests.Integration;

/// <summary>
/// Unit tests for WebhookService covering registration, validation, and webhook operations.
/// </summary>
public sealed class WebhookServiceTests
{
    private readonly Mock<IWebhookRepository> _webhookRepositoryMock;
    private readonly Mock<IWebhookDeliveryRepository> _deliveryRepositoryMock;
    private readonly Mock<FeatureFlags.Integration.IHttpClientFactory> _httpClientFactoryMock;
    private readonly Mock<ILogger<WebhookService>> _loggerMock;
    private readonly ILogger<WebhookServiceTests> _logger;
    private readonly WebhookService _service;

    public WebhookServiceTests()
    {
        _webhookRepositoryMock = new Mock<IWebhookRepository>();
        _deliveryRepositoryMock = new Mock<IWebhookDeliveryRepository>();
        _httpClientFactoryMock = new Mock<FeatureFlags.Integration.IHttpClientFactory>();
        _httpClientFactoryMock.Setup(f => f.CreateWebhookClient()).Returns(() => new HttpClient());
        _loggerMock = new Mock<ILogger<WebhookService>>();

        var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
        _logger = loggerFactory.CreateLogger<WebhookServiceTests>();

        _service = new WebhookService(
            _webhookRepositoryMock.Object,
            _deliveryRepositoryMock.Object,
            _httpClientFactoryMock.Object,
            _loggerMock.Object);
    }

    [Fact]
    public async Task RegisterWebhookAsync_WithValidUrl_CreatesWebhook()
    {
        _logger.LogInformation("Starting RegisterWebhookAsync_WithValidUrl_CreatesWebhook test");
        // Arrange
        var url = "https://example.com/webhook";
        var description = "Test Webhook";
        var eventTypes = WebhookEventType.FeatureFlagUpdated | WebhookEventType.FeatureFlagCreated;
        var createdBy = "admin";

        var webhook = new Webhook
        {
            Id = 1,
            Url = url,
            Description = description,
            EventTypes = eventTypes,
            CreatedBy = createdBy,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            IsActive = true
        };

        _webhookRepositoryMock
            .Setup(r => r.CreateAsync(It.IsAny<Webhook>()))
            .ReturnsAsync(webhook);

        // Act
        var result = await _service.RegisterWebhookAsync(url, description, eventTypes, null, null, createdBy);

        // Assert
        result.Should().NotBeNull();
        result.Url.Should().Be(url);
        result.Description.Should().Be(description);
        result.EventTypes.Should().Be(eventTypes);

        _logger.LogInformation("Completed RegisterWebhookAsync_WithValidUrl_CreatesWebhook test with result: {Result}", result?.Id);
    }

    [Fact]
    public async Task RegisterWebhookAsync_WithInvalidUrl_ThrowsArgumentException()
    {
        // Arrange
        var invalidUrl = "not-a-valid-url";
        var description = "Test Webhook";
        var eventTypes = WebhookEventType.FeatureFlagUpdated;

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.RegisterWebhookAsync(invalidUrl, description, eventTypes, null, null, "admin"));
    }

    [Fact]
    public async Task GetWebhookAsync_WithValidId_ReturnsWebhook()
    {
        // Arrange
        var webhookId = 1;
        var webhook = new Webhook
        {
            Id = webhookId,
            Url = "https://example.com/webhook",
            Description = "Test Webhook",
            IsActive = true
        };

        _webhookRepositoryMock
            .Setup(r => r.GetByIdAsync(webhookId))
            .ReturnsAsync(webhook);

        // Act
        var result = await _service.GetWebhookAsync(webhookId);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(webhookId);
        result.Url.Should().Be("https://example.com/webhook");
    }

    [Fact]
    public async Task GetWebhookAsync_WithInvalidId_ReturnsNull()
    {
        // Arrange
        _webhookRepositoryMock
            .Setup(r => r.GetByIdAsync(It.IsAny<int>()))
            .ReturnsAsync((Webhook?)null);

        // Act
        var result = await _service.GetWebhookAsync(999);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task GetActiveWebhooksAsync_WithMatchingEventType_ReturnsWebhooks()
    {
        // Arrange
        var eventType = WebhookEventType.FeatureFlagUpdated;
        var webhooks = new List<Webhook>
        {
            new Webhook
            {
                Id = 1,
                Url = "https://example.com/webhook",
                EventTypes = WebhookEventType.FeatureFlagUpdated,
                IsActive = true
            },
            new Webhook
            {
                Id = 2,
                Url = "https://example.com/webhook2",
                EventTypes = WebhookEventType.FeatureFlagCreated,
                IsActive = true
            }
        };

        _webhookRepositoryMock
            .Setup(r => r.GetActiveAsync())
            .ReturnsAsync(webhooks);

        // Act
        var result = await _service.GetActiveWebhooksAsync(eventType);

        // Assert
        result.Should().HaveCount(1);
        result[0].EventTypes.Should().HaveFlag(WebhookEventType.FeatureFlagUpdated);
    }

    [Fact]
    public async Task GetActiveWebhooksAsync_WithNoneMatching_ReturnsEmpty()
    {
        // Arrange
        var eventType = WebhookEventType.FeatureFlagDeleted;
        _webhookRepositoryMock
            .Setup(r => r.GetActiveAsync())
            .ReturnsAsync(new List<Webhook>());

        // Act
        var result = await _service.GetActiveWebhooksAsync(eventType);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateWebhookAsync_WithValidData_UpdatesWebhook()
    {
        // Arrange
        var webhookId = 1;
        var newUrl = "https://example.com/webhook-updated";
        var newDescription = "Updated Webhook";
        var newEventTypes = WebhookEventType.FeatureFlagUpdated | WebhookEventType.FeatureFlagDeleted;

        var existingWebhook = new Webhook
        {
            Id = webhookId,
            Url = "https://example.com/webhook",
            Description = "Original",
            EventTypes = WebhookEventType.FeatureFlagUpdated,
            IsActive = true
        };

        _webhookRepositoryMock
            .Setup(r => r.GetByIdAsync(webhookId))
            .ReturnsAsync(existingWebhook);

        _webhookRepositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<Webhook>()))
            .ReturnsAsync(true);

        // Act
        var result = await _service.UpdateWebhookAsync(webhookId, newUrl, newDescription, newEventTypes);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateWebhookAsync_WithNonexistentId_ReturnsFalse()
    {
        // Arrange
        _webhookRepositoryMock
            .Setup(r => r.GetByIdAsync(It.IsAny<int>()))
            .ReturnsAsync((Webhook?)null);

        // Act
        var result = await _service.UpdateWebhookAsync(999, "https://example.com/webhook", "New Description", WebhookEventType.FeatureFlagUpdated);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task DeleteWebhookAsync_WithValidId_DeletesWebhook()
    {
        // Arrange
        var webhookId = 1;
        var webhook = new Webhook { Id = webhookId, Url = "https://example.com/webhook", IsActive = true };

        _webhookRepositoryMock
            .Setup(r => r.GetByIdAsync(webhookId))
            .ReturnsAsync(webhook);

        _webhookRepositoryMock
            .Setup(r => r.DeleteAsync(webhookId))
            .ReturnsAsync(true);

        // Act
        var result = await _service.DeleteWebhookAsync(webhookId);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public async Task DeleteWebhookAsync_WithNonexistentId_ReturnsFalse()
    {
        // Arrange
        _webhookRepositoryMock
            .Setup(r => r.GetByIdAsync(It.IsAny<int>()))
            .ReturnsAsync((Webhook?)null);

        // Act
        var result = await _service.DeleteWebhookAsync(999);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task TriggerWebhooksAsync_WithMatchingEventType_CallsActiveWebhooks()
    {
        // Arrange
        var eventType = WebhookEventType.FeatureFlagUpdated;
        var flag = new FeatureFlag { Id = 1, Key = "test-flag", IsEnabled = true };
        var webhooks = new List<Webhook>
        {
            new Webhook
            {
                Id = 1,
                Url = "https://example.com/webhook",
                EventTypes = WebhookEventType.FeatureFlagUpdated,
                IsActive = true
            }
        };

        _webhookRepositoryMock
            .Setup(r => r.GetActiveAsync())
            .ReturnsAsync(webhooks);

        // Act
        await _service.TriggerWebhooksAsync(eventType, flag, "admin");

        // Assert
        _webhookRepositoryMock.Verify(r => r.GetActiveAsync(), Times.Once);
    }

    [Fact]
    public async Task RetryFailedDeliveriesAsync_ProcessesRetries()
    {
        // Arrange
        var deliveries = new List<WebhookDelivery>
        {
            new WebhookDelivery
            {
                Id = 1,
                WebhookId = 1,
                Payload = "{}"
            }
        };

        _deliveryRepositoryMock
            .Setup(r => r.GetPendingRetriesAsync())
            .ReturnsAsync(deliveries);

        _webhookRepositoryMock
            .Setup(r => r.GetByIdAsync(It.IsAny<int>()))
            .ReturnsAsync(new Webhook { Id = 1, Url = "https://example.com/webhook", IsActive = true });

        // Act
        await _service.RetryFailedDeliveriesAsync();

        // Assert - Should attempt to retry
        _deliveryRepositoryMock.Verify(r => r.GetPendingRetriesAsync(), Times.Once);
    }

    [Fact]
    public async Task GetActiveWebhooksAsync_FiltersInactiveWebhooks()
    {
        // Arrange
        var webhooks = new List<Webhook>
        {
            new Webhook
            {
                Id = 1,
                Url = "https://example.com/webhook1",
                EventTypes = WebhookEventType.FeatureFlagUpdated,
                IsActive = true
            },
            new Webhook
            {
                Id = 2,
                Url = "https://example.com/webhook2",
                EventTypes = WebhookEventType.FeatureFlagUpdated,
                IsActive = false
            }
        };

        _webhookRepositoryMock
            .Setup(r => r.GetActiveAsync())
            .ReturnsAsync(webhooks.Where(w => w.IsActive).ToList());

        // Act
        var result = await _service.GetActiveWebhooksAsync(WebhookEventType.FeatureFlagUpdated);

        // Assert
        result.Should().HaveCount(1);
        result[0].IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task RegisterWebhookAsync_WithFeatureFlagKey_CreatesWebhookWithFilter()
    {
        // Arrange
        var url = "https://example.com/webhook";
        var description = "Test Webhook";
        var eventTypes = WebhookEventType.FeatureFlagUpdated;
        var featureFlagKey = "specific-flag";
        var secret = "webhook-secret";
        var createdBy = "admin";

        var webhook = new Webhook
        {
            Id = 1,
            Url = url,
            Description = description,
            EventTypes = eventTypes,
            FeatureFlagKey = featureFlagKey,
            Secret = secret,
            CreatedBy = createdBy,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            IsActive = true
        };

        _webhookRepositoryMock
            .Setup(r => r.CreateAsync(It.IsAny<Webhook>()))
            .ReturnsAsync(webhook);

        // Act
        var result = await _service.RegisterWebhookAsync(url, description, eventTypes, featureFlagKey, secret, createdBy);

        // Assert
        result.Should().NotBeNull();
        result.FeatureFlagKey.Should().Be(featureFlagKey);
        result.Secret.Should().Be(secret);
    }

    /// <summary>
    /// Capturing handler that records all requests sent through it for verification.
    /// </summary>
    private sealed class CapturingHandler : HttpMessageHandler
    {
        private readonly List<CapturedRequest> _requests = new();
        private readonly HttpResponseMessage _response;

        public CapturingHandler(HttpResponseMessage? response = null)
        {
            _response = response ?? new HttpResponseMessage(HttpStatusCode.OK);
        }

        public IReadOnlyList<CapturedRequest> Requests => _requests;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var content = request.Content is not null ? await request.Content.ReadAsStringAsync() : string.Empty;
            var headers = request.Headers.ToDictionary(h => h.Key, h => h.Value.ToList());
            _requests.Add(new CapturedRequest
            {
                Method = request.Method,
                RequestUri = request.RequestUri,
                Headers = headers,
                Content = content
            });
            return _response;
        }

        public sealed class CapturedRequest
        {
            public HttpMethod Method { get; set; } = HttpMethod.Get;
            public Uri? RequestUri { get; set; }
            public Dictionary<string, List<string>> Headers { get; set; } = new();
            public string Content { get; set; } = string.Empty;
        }
    }

    [Fact]
    public async Task SendWebhookAsync_ConcurrentDeliveries_EachCarriesOwnSignature()
    {
        // Arrange
        var handler1 = new CapturingHandler();
        var handler2 = new CapturingHandler();

        var client1 = new HttpClient(handler1);
        var client2 = new HttpClient(handler2);

        var factoryMock = new Mock<FeatureFlags.Integration.IHttpClientFactory>();
        var callCount = 0;
        factoryMock.Setup(f => f.CreateWebhookClient()).Returns(() =>
        {
            return callCount++ % 2 == 0 ? client1 : client2;
        });

        var webhookRepositoryMock = new Mock<IWebhookRepository>();
        var deliveryRepositoryMock = new Mock<IWebhookDeliveryRepository>();

        var service = new WebhookService(
            webhookRepositoryMock.Object,
            deliveryRepositoryMock.Object,
            factoryMock.Object,
            Mock.Of<ILogger<WebhookService>>());

        var webhook1 = new Webhook
        {
            Id = 1,
            Url = "https://webhook1.example.com",
            Secret = "secret1",
            IsActive = true,
            MaxRetries = 3,
            RetryDelaySeconds = 60
        };

        var webhook2 = new Webhook
        {
            Id = 2,
            Url = "https://webhook2.example.com",
            Secret = "secret2",
            IsActive = true,
            MaxRetries = 3,
            RetryDelaySeconds = 60
        };

        var payload1 = """{"eventType":"FeatureFlagUpdated","featureFlagKey":"flag1"}""";
        var payload2 = """{"eventType":"FeatureFlagUpdated","featureFlagKey":"flag2"}""";

        // Act - send two concurrent deliveries
        var task1 = service.GetType()
            .GetMethod("SendWebhookAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .Invoke(service, new object?[] { webhook1, payload1, null, "FeatureFlagUpdated" }) as Task;

        var task2 = service.GetType()
            .GetMethod("SendWebhookAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .Invoke(service, new object?[] { webhook2, payload2, null, "FeatureFlagUpdated" }) as Task;

        await Task.WhenAll(task1!, task2!);

        // Assert - each request should have only its own signature
        handler1.Requests.Should().HaveCount(1);
        handler2.Requests.Should().HaveCount(1);

        var request1 = handler1.Requests[0];
        var request2 = handler2.Requests[0];

        // Verify webhook1's request has only secret1's signature
        request1.Headers.TryGetValue("X-Hub-Signature-256", out var sigs1).Should().BeTrue();
        var sig1 = sigs1!.Single();
        var expectedSig1 = HashingUtilities.ComputeHmacSha256(payload1, "secret1");
        sig1.Should().Be($"sha256={expectedSig1}");

        // Verify webhook2's request has only secret2's signature
        request2.Headers.TryGetValue("X-Hub-Signature-256", out var sigs2).Should().BeTrue();
        var sig2 = sigs2!.Single();
        var expectedSig2 = HashingUtilities.ComputeHmacSha256(payload2, "secret2");
        sig2.Should().Be($"sha256={expectedSig2}");

        // Verify no cross-contamination: request1 should not have secret2's signature
        sig1.Should().NotBe($"sha256={expectedSig2}");
        sig2.Should().NotBe($"sha256={expectedSig1}");
    }

    [Fact]
    public async Task SendWebhookAsync_SignatureEqualsComputedHmacOfExactBody()
    {
        // Arrange
        var handler = new CapturingHandler();
        var client = new HttpClient(handler);

        var factoryMock = new Mock<FeatureFlags.Integration.IHttpClientFactory>();
        factoryMock.Setup(f => f.CreateWebhookClient()).Returns(client);

        var webhookRepositoryMock = new Mock<IWebhookRepository>();
        var deliveryRepositoryMock = new Mock<IWebhookDeliveryRepository>();

        var service = new WebhookService(
            webhookRepositoryMock.Object,
            deliveryRepositoryMock.Object,
            factoryMock.Object,
            Mock.Of<ILogger<WebhookService>>());

        var webhook = new Webhook
        {
            Id = 1,
            Url = "https://example.com/webhook",
            Secret = "test-secret",
            IsActive = true,
            MaxRetries = 3,
            RetryDelaySeconds = 60
        };

        var payload = """{"eventType":"FeatureFlagUpdated","featureFlagKey":"test-flag","data":{"value":123}}""";

        // Act
        var method = service.GetType()
            .GetMethod("SendWebhookAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        await (Task)method.Invoke(service, new object?[] { webhook, payload, null, "FeatureFlagUpdated" })!;

        // Assert
        handler.Requests.Should().HaveCount(1);
        var request = handler.Requests[0];

        // Verify the signature matches the exact body sent
        request.Headers.TryGetValue("X-Hub-Signature-256", out var sigs).Should().BeTrue();
        var signature = sigs!.Single();
        var expectedSignature = HashingUtilities.ComputeHmacSha256(payload, "test-secret");
        signature.Should().Be($"sha256={expectedSignature}");

        // Verify the body content matches exactly
        request.Content.Should().Be(payload);
    }

    [Fact]
    public async Task SendWebhookAsync_InvalidAuthorizationHeader_TreatedAsFailedDelivery()
    {
        // Arrange
        var handler = new CapturingHandler();
        var client = new HttpClient(handler);

        var factoryMock = new Mock<FeatureFlags.Integration.IHttpClientFactory>();
        factoryMock.Setup(f => f.CreateWebhookClient()).Returns(client);

        var webhookRepositoryMock = new Mock<IWebhookRepository>();
        var deliveryRepositoryMock = new Mock<IWebhookDeliveryRepository>();

        var service = new WebhookService(
            webhookRepositoryMock.Object,
            deliveryRepositoryMock.Object,
            factoryMock.Object,
            Mock.Of<ILogger<WebhookService>>());

        var webhook = new Webhook
        {
            Id = 1,
            Url = "https://example.com/webhook",
            AuthorizationHeader = "Invalid\0Header", // Contains null char - invalid
            IsActive = true,
            MaxRetries = 3,
            RetryDelaySeconds = 60
        };

        var payload = """{"eventType":"FeatureFlagUpdated"}""";

        // Act
        var method = service.GetType()
            .GetMethod("SendWebhookAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        await (Task)method.Invoke(service, new object?[] { webhook, payload, null, "FeatureFlagUpdated" })!;

        // Assert - delivery should be marked as failed due to FormatException
        deliveryRepositoryMock.Verify(r => r.CreateAsync(It.IsAny<WebhookDelivery>()), Times.Once);
    }

    [Fact]
    public async Task SendWebhookAsync_DoesNotDisposeFactoryClient()
    {
        // Arrange
        var handler = new CapturingHandler();
        var client = new HttpClient(handler);

        var factoryMock = new Mock<FeatureFlags.Integration.IHttpClientFactory>();
        factoryMock.Setup(f => f.CreateWebhookClient()).Returns(client);

        var webhookRepositoryMock = new Mock<IWebhookRepository>();
        var deliveryRepositoryMock = new Mock<IWebhookDeliveryRepository>();

        var service = new WebhookService(
            webhookRepositoryMock.Object,
            deliveryRepositoryMock.Object,
            factoryMock.Object,
            Mock.Of<ILogger<WebhookService>>());

        var webhook = new Webhook
        {
            Id = 1,
            Url = "https://example.com/webhook",
            IsActive = true,
            MaxRetries = 3,
            RetryDelaySeconds = 60
        };

        var payload = """{"eventType":"FeatureFlagUpdated"}""";

        // Act - send multiple deliveries using the same factory client
        var method = service.GetType()
            .GetMethod("SendWebhookAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

        await (Task)method.Invoke(service, new object?[] { webhook, payload, null, "FeatureFlagUpdated" })!;
        await (Task)method.Invoke(service, new object?[] { webhook, payload, null, "FeatureFlagUpdated" })!;

        // Assert - client should still be usable (not disposed)
        // The factory should have been called twice, returning the same client instance
        factoryMock.Verify(f => f.CreateWebhookClient(), Times.Exactly(2));

        // Both requests should have gone through
        handler.Requests.Should().HaveCount(2);
    }
}
