#nullable enable
using System.Security.Claims;
using FeatureFlags.Controllers;
using FeatureFlags.Models;
using FeatureFlags.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace FeatureFlags.Tests.Controllers;

public sealed class FeatureFlagControllerTests
{
    private readonly FeatureFlagController _controller;
    private readonly Mock<IFeatureFlagService> _featureFlagServiceMock;
    private readonly Mock<IAuditLogService> _auditLogServiceMock;
    private readonly Mock<ILogger<FeatureFlagController>> _loggerMock;

    public FeatureFlagControllerTests()
    {
        _featureFlagServiceMock = new Mock<IFeatureFlagService>();
        _auditLogServiceMock = new Mock<IAuditLogService>();
        _loggerMock = new Mock<ILogger<FeatureFlagController>>();

        _controller = new FeatureFlagController(
            _featureFlagServiceMock.Object,
            _auditLogServiceMock.Object,
            _loggerMock.Object);

        var user = new ClaimsPrincipal(new ClaimsIdentity(new Claim[]
        {
            new Claim(ClaimTypes.Name, "testuser"),
        }, "mock"));

        _controller.ControllerContext = new ControllerContext()
        {
            HttpContext = new DefaultHttpContext() { User = user }
        };
    }

    [Fact]
    public async Task EvaluateFeatureFlag_WithValidRequest_ReturnsOk()
    {
        // Arrange
        var request = new EvaluationRequest { FeatureFlagKey = "test-flag", UserId = "user1", Email = "user@test.com" };
        _featureFlagServiceMock
            .Setup(s => s.IsEnabledAsync(request.FeatureFlagKey, It.IsAny<UserContext>()))
            .ReturnsAsync(true);

        // Act
        var result = await _controller.EvaluateFeatureFlag(request);

        // Assert
        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task EvaluateFeatureFlag_WithNullRequest_ReturnsBadRequest()
    {
        // Act
        var result = await _controller.EvaluateFeatureFlag(null!);

        // Assert
        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task GetByKey_WithValidKey_ReturnsOk()
    {
        // Arrange
        var key = "test-flag";
        var flag = new FeatureFlag { Id = 1, Key = key };
        _featureFlagServiceMock
            .Setup(s => s.GetFeatureFlagByKeyAsync(key))
            .ReturnsAsync(flag);

        // Act
        var result = await _controller.GetByKey(key);

        // Assert
        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task GetByKey_WithNonExistentKey_ReturnsNotFound()
    {
        // Arrange
        _featureFlagServiceMock
            .Setup(s => s.GetFeatureFlagByKeyAsync("missing"))
            .ReturnsAsync((FeatureFlag?)null);

        // Act
        var result = await _controller.GetByKey("missing");

        // Assert
        result.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task Create_WithValidFeatureFlag_ReturnsCreatedAtAction()
    {
        // Arrange
        var flag = new FeatureFlag { Key = "new-flag", DisplayName = "New Flag" };
        _featureFlagServiceMock
            .Setup(s => s.CreateFeatureFlagAsync(flag, It.IsAny<string>()))
            .ReturnsAsync(flag);

        // Act
        var result = await _controller.Create(flag);

        // Assert
        result.Should().BeOfType<CreatedAtActionResult>();
    }

    [Fact]
    public async Task Enable_CallsService()
    {
        // Act
        var result = await _controller.Enable(1);

        // Assert
        result.Should().BeOfType<NoContentResult>();
        _featureFlagServiceMock.Verify(s => s.EnableFeatureFlagAsync(1, It.IsAny<string>()), Times.Once);
    }

    [Theory]
    [InlineData("\"abc123\"")]
    [InlineData("W/\"abc123\"")]
    [InlineData("\"stale\", W/\"abc123\", \"other\"")]
    [InlineData("*")]
    public async Task EvaluateAllGet_WhenIfNoneMatchMatches_ReturnsNotModified(string ifNoneMatch)
    {
        // Arrange
        SetupCurrentETag("abc123");
        _controller.HttpContext.Request.Headers["If-None-Match"] = ifNoneMatch;

        // Act
        var result = await _controller.EvaluateAllGet(userId: "user1", email: "user@test.com", includeETag: true);

        // Assert
        result.Should().BeOfType<StatusCodeResult>().Which.StatusCode.Should().Be(304);
        _controller.HttpContext.Response.Headers["ETag"].ToString().Should().Be("\"abc123\"");
        _featureFlagServiceMock.Verify(
            s => s.EvaluateAllAsync(It.IsAny<UserContext>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task EvaluateAllGet_WhenETagMismatches_ReturnsOkWithQuotedETag()
    {
        // Arrange
        SetupCurrentETag("abc123");
        SetupEvaluateAll();
        _controller.HttpContext.Request.Headers["If-None-Match"] = "\"stale\"";

        // Act
        var result = await _controller.EvaluateAllGet(userId: "user1", email: "user@test.com", includeETag: true);

        // Assert
        result.Should().BeOfType<OkObjectResult>();
        _controller.HttpContext.Response.Headers["ETag"].ToString().Should().Be("\"abc123\"");
    }

    [Fact]
    public async Task EvaluateAll_WhenIfNoneMatchMatches_ReturnsNotModified()
    {
        // Arrange
        SetupCurrentETag("abc123");
        _controller.HttpContext.Request.Headers["If-None-Match"] = "W/\"abc123\"";
        var request = new FeatureFlags.Controllers.BulkEvaluationRequest
        {
            UserContext = new UserContext { UserId = "user1", Email = "user@test.com" },
            IncludeETag = true
        };

        // Act
        var result = await _controller.EvaluateAll(request);

        // Assert
        result.Should().BeOfType<StatusCodeResult>().Which.StatusCode.Should().Be(304);
        _featureFlagServiceMock.Verify(
            s => s.EvaluateAllAsync(It.IsAny<UserContext>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task EvaluateAll_WhenETagMismatches_ReturnsOkWithQuotedETagInHeaderAndBody()
    {
        // Arrange
        SetupCurrentETag("abc123");
        SetupEvaluateAll();
        _controller.HttpContext.Request.Headers["If-None-Match"] = "\"stale\"";
        var request = new FeatureFlags.Controllers.BulkEvaluationRequest
        {
            UserContext = new UserContext { UserId = "user1", Email = "user@test.com" },
            IncludeETag = true
        };

        // Act
        var result = await _controller.EvaluateAll(request);

        // Assert
        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<FeatureFlags.Controllers.BulkEvaluationResponse>().Which.ETag.Should().Be("\"abc123\"");
        _controller.HttpContext.Response.Headers["ETag"].ToString().Should().Be("\"abc123\"");
    }

    private void SetupCurrentETag(string opaqueTag)
    {
        _featureFlagServiceMock
            .Setup(s => s.GetFeatureFlagsETagAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(opaqueTag);
    }

    private void SetupEvaluateAll()
    {
        _featureFlagServiceMock
            .Setup(s => s.EvaluateAllAsync(It.IsAny<UserContext>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, BulkEvaluationResult>());
    }
}
