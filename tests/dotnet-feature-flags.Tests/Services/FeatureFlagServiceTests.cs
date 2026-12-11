#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// ====================================================================

using FeatureFlags.Configuration;
using FeatureFlags.Enums;
using FeatureFlags.Exceptions;
using FeatureFlags.Models;
using FeatureFlags.Repository;
using FeatureFlags.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace FeatureFlags.Tests.Services;

/// <summary>
/// Unit tests for FeatureFlagService covering flag evaluation, routing by rollout type,
/// and validation of inputs using mocked repository dependencies.
/// </summary>
public sealed class FeatureFlagServiceTests
{
    private readonly FeatureFlagService _service;
    private readonly Mock<IFeatureFlagRepository> _featureFlagRepositoryMock;
    private readonly Mock<IAuditLogRepository> _auditLogRepositoryMock;
    private readonly Mock<IRuleEvaluationService> _ruleEvaluationServiceMock;
    private readonly Mock<IPercentageRolloutService> _percentageRolloutServiceMock;
    private readonly Mock<ILogger<FeatureFlagService>> _loggerMock;

    public FeatureFlagServiceTests()
    {
        _featureFlagRepositoryMock = new Mock<IFeatureFlagRepository>();
        _auditLogRepositoryMock = new Mock<IAuditLogRepository>();
        _ruleEvaluationServiceMock = new Mock<IRuleEvaluationService>();
        _percentageRolloutServiceMock = new Mock<IPercentageRolloutService>();
        _loggerMock = new Mock<ILogger<FeatureFlagService>>();

        var evaluationLogService = new FlagEvaluationLogService(Mock.Of<ILogger<FlagEvaluationLogService>>());
        var options = Options.Create(new FeatureFlagOptions());

        _service = new FeatureFlagService(
            _featureFlagRepositoryMock.Object,
            _auditLogRepositoryMock.Object,
            _ruleEvaluationServiceMock.Object,
            _percentageRolloutServiceMock.Object,
            evaluationLogService,
            options,
            _loggerMock.Object);
    }

    [Fact]
    public async Task GetFeatureFlagsETagAsync_WhenOnlyRuleOrConditionChanges_ReturnsDifferentETag()
    {
        // Arrange — flag and rule UpdatedAt stay the same, so only the nested rule/condition data can change the hash
        var updatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var condition = new Condition
        {
            Id = 100, RuleId = 10, AttributeName = "country", Operator = ConditionOperator.Equals,
            ExpectedValue = "US", IsActive = true
        };
        var rule = new Rule
        {
            Id = 10, FeatureFlagId = 1, Name = "us-users", Priority = 1, IsActive = true,
            ConditionLogic = "AND", UpdatedAt = updatedAt, Conditions = new List<Condition> { condition }
        };
        var flag = new FeatureFlag
        {
            Id = 1, Key = "beta", IsEnabled = true, UpdatedAt = updatedAt, Rules = new List<Rule> { rule }
        };
        _featureFlagRepositoryMock
            .Setup(r => r.GetAllWithRulesAsync())
            .ReturnsAsync(new List<FeatureFlag> { flag });

        // Act
        var original = await _service.GetFeatureFlagsETagAsync();
        condition.ExpectedValue = "DE";
        var afterConditionChange = await _service.GetFeatureFlagsETagAsync();
        rule.Priority = 2;
        var afterPriorityChange = await _service.GetFeatureFlagsETagAsync();

        // Assert
        afterConditionChange.Should().NotBe(original);
        afterPriorityChange.Should().NotBe(afterConditionChange);
    }

    [Fact]
    public async Task IsEnabledAsync_WithEmptyKey_ThrowsArgumentException()
    {
        // Arrange
        var userContext = new UserContext { UserId = "user1", Email = "user@test.com" };

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _service.IsEnabledAsync(string.Empty, userContext));
    }

    [Fact]
    public async Task IsEnabledAsync_WithInvalidUserContext_ThrowsInvalidOperationException()
    {
        // Arrange — UserId is absent, making context invalid
        var userContext = new UserContext { Email = "user@test.com" };

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.IsEnabledAsync("some-flag", userContext));
    }

    [Fact]
    public async Task IsEnabledAsync_WhenFlagNotFound_ReturnsFalse()
    {
        // Arrange
        var userContext = new UserContext { UserId = "user1", Email = "user@test.com" };
        _featureFlagRepositoryMock
            .Setup(r => r.GetByKeyAsync("missing-flag"))
            .ReturnsAsync((FeatureFlag?)null);

        // Act
        var result = await _service.IsEnabledAsync("missing-flag", userContext);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task IsEnabledAsync_WhenFlagIsDisabled_ReturnsFalse()
    {
        // Arrange
        var userContext = new UserContext { UserId = "user1", Email = "user@test.com" };
        _featureFlagRepositoryMock
            .Setup(r => r.GetByKeyAsync("disabled-flag"))
            .ReturnsAsync(new FeatureFlag { Id = 1, Key = "disabled-flag", IsEnabled = false, RolloutType = RolloutType.Full });

        // Act
        var result = await _service.IsEnabledAsync("disabled-flag", userContext);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task IsEnabledAsync_WithFullRolloutAndEnabledFlag_ReturnsTrue()
    {
        // Arrange
        var userContext = new UserContext { UserId = "user1", Email = "user@test.com" };
        _featureFlagRepositoryMock
            .Setup(r => r.GetByKeyAsync("full-flag"))
            .ReturnsAsync(new FeatureFlag { Id = 1, Key = "full-flag", IsEnabled = true, RolloutType = RolloutType.Full });

        // Act
        var result = await _service.IsEnabledAsync("full-flag", userContext);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public async Task IsEnabledAsync_WithNoneRolloutAndEnabledFlag_ReturnsFalse()
    {
        // Arrange
        var userContext = new UserContext { UserId = "user1", Email = "user@test.com" };
        _featureFlagRepositoryMock
            .Setup(r => r.GetByKeyAsync("none-flag"))
            .ReturnsAsync(new FeatureFlag { Id = 1, Key = "none-flag", IsEnabled = true, RolloutType = RolloutType.None });

        // Act
        var result = await _service.IsEnabledAsync("none-flag", userContext);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task IsEnabledAsync_WithPercentageRollout_DelegatesToPercentageService()
    {
        // Arrange
        var userContext = new UserContext { UserId = "user1", Email = "user@test.com" };
        var flag = new FeatureFlag { Id = 1, Key = "pct-flag", IsEnabled = true, RolloutType = RolloutType.Percentage, PercentageRollout = 50 };
        _featureFlagRepositoryMock.Setup(r => r.GetByKeyAsync("pct-flag")).ReturnsAsync(flag);
        _percentageRolloutServiceMock.Setup(s => s.EvaluateAsync(flag, userContext)).ReturnsAsync(true);

        // Act
        var result = await _service.IsEnabledAsync("pct-flag", userContext);

        // Assert
        result.Should().BeTrue();
        _percentageRolloutServiceMock.Verify(s => s.EvaluateAsync(flag, userContext), Times.Once);
    }

    [Fact]
    public async Task CreateFeatureFlagAsync_WhenKeyAlreadyExists_ThrowsInvalidOperationException()
    {
        // Arrange
        var featureFlag = new FeatureFlag { Key = "existing-flag", DisplayName = "Existing Flag", RolloutType = RolloutType.Full };
        _featureFlagRepositoryMock
            .Setup(r => r.KeyExistsAsync("existing-flag"))
            .ReturnsAsync(true);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateFeatureFlagAsync(featureFlag, "admin"));
    }

    [Fact]
    public async Task CreateFeatureFlagAsync_WithInvalidDefinition_ThrowsWithAllViolationsAndDoesNotPersist()
    {
        // Arrange
        var featureFlag = new FeatureFlag
        {
            Key = "bad key!",
            DisplayName = "Bad Flag",
            RolloutType = RolloutType.Percentage,
            PercentageRollout = 150
        };

        // Act & Assert
        var act = () => _service.CreateFeatureFlagAsync(featureFlag, "admin");

        var exception = (await act.Should().ThrowAsync<InvalidFlagDefinitionException>()).Which;
        exception.Violations.Should().HaveCount(2);
        exception.Message.Should().Contain("must match ^[a-zA-Z0-9_-]+$");
        exception.Message.Should().Contain("PercentageRollout must be between 0 and 100 inclusive (was 150).");
        _featureFlagRepositoryMock.Verify(r => r.KeyExistsAsync(It.IsAny<string>()), Times.Never);
        _featureFlagRepositoryMock.Verify(r => r.AddAsync(It.IsAny<FeatureFlag>()), Times.Never);
    }

    [Fact]
    public async Task CreateFeatureFlagAsync_WithValidDefinition_PersistsFlag()
    {
        // Arrange
        var featureFlag = new FeatureFlag
        {
            Key = "valid-flag",
            DisplayName = "Valid Flag",
            RolloutType = RolloutType.Percentage,
            PercentageRollout = 100
        };
        _featureFlagRepositoryMock
            .Setup(r => r.KeyExistsAsync("valid-flag"))
            .ReturnsAsync(false);
        _featureFlagRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<FeatureFlag>()))
            .ReturnsAsync((FeatureFlag f) => f);

        // Act
        var created = await _service.CreateFeatureFlagAsync(featureFlag, "admin");

        // Assert
        created.Key.Should().Be("valid-flag");
        _featureFlagRepositoryMock.Verify(r => r.AddAsync(It.IsAny<FeatureFlag>()), Times.Once);
    }

    [Fact]
    public async Task GetStaleFlagsAsync_WithNegativeTimeSpan_ThrowsArgumentException()
    {
        // Arrange
        var negativeTimeSpan = TimeSpan.FromDays(-30);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _service.GetStaleFlagsAsync(negativeTimeSpan));
    }

    [Fact]
    public async Task GetStaleFlagsAsync_WithValidTimeSpan_ReturnsStaleFlags()
    {
        // Arrange
        var oldDate = DateTime.UtcNow.AddDays(-45);
        var staleFlag1 = new FeatureFlag { Id = 1, Key = "old-flag-1", DisplayName = "Old Flag 1", UpdatedAt = oldDate.AddDays(-10) };
        var staleFlag2 = new FeatureFlag { Id = 2, Key = "old-flag-2", DisplayName = "Old Flag 2", UpdatedAt = oldDate.AddDays(-5) };

        var staleFlags = new List<FeatureFlag> { staleFlag1, staleFlag2 };

        _featureFlagRepositoryMock
            .Setup(r => r.GetStaleFlagsAsync(It.IsAny<TimeSpan>()))
            .ReturnsAsync(staleFlags);

        // Act
        var result = await _service.GetStaleFlagsAsync(TimeSpan.FromDays(30));

        // Assert
        result.Should().BeEquivalentTo(staleFlags);
        _featureFlagRepositoryMock.Verify(r => r.GetStaleFlagsAsync(TimeSpan.FromDays(30)), Times.Once);
    }
}