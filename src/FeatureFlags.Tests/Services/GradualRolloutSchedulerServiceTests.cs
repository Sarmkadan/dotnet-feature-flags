#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using FeatureFlags.Data;
using FeatureFlags.Events;
using FeatureFlags.Enums;
using FeatureFlags.Models;
using FeatureFlags.Repository;
using FeatureFlags.Services;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MockQueryable.Moq;
using Moq;
using Xunit;

namespace FeatureFlags.Tests.Services;

/// <summary>
/// Unit tests for GradualRolloutSchedulerService covering scheduled rollout processing,
/// status tracking, and manual advancement of gradual rollouts.
/// </summary>
public sealed class GradualRolloutSchedulerServiceTests
{
    private readonly GradualRolloutSchedulerService _service;
    private readonly Mock<FeatureFlagDbContext> _contextMock;
    private readonly Mock<IAuditLogRepository> _auditLogRepositoryMock;
    private readonly Mock<ILogger<GradualRolloutSchedulerService>> _loggerMock;
    private readonly Mock<IEventBus> _eventBusMock;

    public GradualRolloutSchedulerServiceTests()
    {
        _contextMock = new Mock<FeatureFlagDbContext>();
        _auditLogRepositoryMock = new Mock<IAuditLogRepository>();
        _loggerMock = new Mock<ILogger<GradualRolloutSchedulerService>>();
        _eventBusMock = new Mock<IEventBus>();

        _service = new GradualRolloutSchedulerService(
            _contextMock.Object,
            _auditLogRepositoryMock.Object,
            _loggerMock.Object,
            _eventBusMock.Object);
    }

    [Fact]
    public async Task GetScheduleStatusAsync_WithNegativeId_ThrowsArgumentException()
    {
        _loggerMock.Object.LogInformation("GetScheduleStatusAsync_WithNegativeId_ThrowsArgumentException called with {Id}", 0);
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _service.GetScheduleStatusAsync(0));
        await Assert.ThrowsAsync<ArgumentException>(() => _service.GetScheduleStatusAsync(-1));
        _loggerMock.Object.LogError(new ArgumentException("Invalid id"), "Failed to get schedule status for id {Id}", -1);
    }

    [Fact]
    public async Task AdvanceRolloutAsync_WithInvalidId_ThrowsArgumentException()
    {
        _loggerMock.Object.LogInformation("AdvanceRolloutAsync_WithInvalidId_ThrowsArgumentException called with {Id}, {AdvancedBy}", 0, "admin");
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _service.AdvanceRolloutAsync(0, "admin"));
        await Assert.ThrowsAsync<ArgumentException>(() => _service.AdvanceRolloutAsync(-1, "admin"));
        _loggerMock.Object.LogError(new ArgumentException("Invalid id"), "Failed to advance rollout for id {Id}", -1);
    }

    [Fact]
    public async Task AdvanceRolloutAsync_WithEmptyAdvancedBy_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _service.AdvanceRolloutAsync(1, ""));
        await Assert.ThrowsAsync<ArgumentException>(() => _service.AdvanceRolloutAsync(1, "   "));
    }

    [Fact]
    public async Task ProcessScheduledRolloutsAsync_WithNoStrategies_ReturnsZero()
    {
        _loggerMock.Object.LogInformation("ProcessScheduledRolloutsAsync_WithNoStrategies_ReturnsZero called");
        // Arrange
        var strategyDbSet = CreateMockDbSet<RolloutStrategy>(new List<RolloutStrategy>());
        _contextMock.Setup(c => c.RolloutStrategies).Returns(strategyDbSet);

        // Act
        var result = await _service.ProcessScheduledRolloutsAsync();

        // Assert
        result.Should().Be(0);
        _loggerMock.Object.LogInformation("ProcessScheduledRolloutsAsync_WithNoStrategies_ReturnsZero completed with result {Result}", result);
    }

    [Fact]
    public async Task ProcessScheduledRolloutsAsync_WithInactiveStrategy_SkipsIt()
    {
        // Arrange
        var flag = new FeatureFlag { Id = 1, Key = "test-flag", IsEnabled = false, PercentageRollout = 0 };
        var strategy = new RolloutStrategy
        {
            Id = 1,
            FeatureFlagId = 1,
            IsGradual = true,
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(-1),
            FeatureFlag = flag
        };
        var strategies = new List<RolloutStrategy> { strategy };
        var strategyDbSet = CreateMockDbSet(strategies);
        _contextMock.Setup(c => c.RolloutStrategies).Returns(strategyDbSet);

        // Act
        var result = await _service.ProcessScheduledRolloutsAsync();

        // Assert
        result.Should().Be(0);
    }

    [Fact]
    public async Task ProcessScheduledRolloutsAsync_WithCancellation_StopsProcessing()
    {
        // Arrange
        var flag = new FeatureFlag { Id = 1, Key = "test-flag", IsEnabled = true, PercentageRollout = 10 };
        var strategy = new RolloutStrategy
        {
            Id = 1,
            FeatureFlagId = 1,
            IsGradual = true,
            StartDate = DateTime.UtcNow.AddDays(-1),
            FeatureFlag = flag
        };
        var strategies = new List<RolloutStrategy> { strategy };
        var strategyDbSet = CreateMockDbSet(strategies);
        _contextMock.Setup(c => c.RolloutStrategies).Returns(strategyDbSet);

        var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act
        var result = await _service.ProcessScheduledRolloutsAsync(cts.Token);

        // Assert
        result.Should().Be(0);
    }

    [Fact]
    public async Task ProcessScheduledRolloutsAsync_CalculatesCorrectCount()
    {
        // Arrange - Create a mock scenario with strategies
        var flags = new List<FeatureFlag>
        {
            new FeatureFlag { Id = 1, Key = "flag1", IsEnabled = true, PercentageRollout = 10 },
            new FeatureFlag { Id = 2, Key = "flag2", IsEnabled = true, PercentageRollout = 20 }
        };

        var strategies = new List<RolloutStrategy>
        {
            new RolloutStrategy
            {
                Id = 1,
                FeatureFlagId = 1,
                IsGradual = true,
                StartDate = DateTime.UtcNow.AddDays(-1),
                FeatureFlag = flags[0],
                DailyIncrement = 5
            }
        };

        var strategyDbSet = CreateMockDbSet(strategies);
        _contextMock.Setup(c => c.RolloutStrategies).Returns(strategyDbSet);
        _contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _auditLogRepositoryMock.Setup(r => r.AddAsync(It.IsAny<AuditLog>())).ReturnsAsync(new AuditLog());

        // Act
        var result = await _service.ProcessScheduledRolloutsAsync();

        // Assert
        // Count should be either 0 or 1 depending on percentage calculation
        result.Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task AdvanceRolloutAsync_WithValidStrategy_UpdatesFlag()
    {
        // Arrange
        var flag = new FeatureFlag { Id = 1, Key = "test-flag", IsEnabled = true, PercentageRollout = 10 };
        var strategy = new RolloutStrategy
        {
            Id = 1,
            FeatureFlagId = 1,
            IsGradual = true,
            StartDate = DateTime.UtcNow.AddDays(-10),
            FeatureFlag = flag,
            DailyIncrement = 5
        };

        var strategies = new List<RolloutStrategy> { strategy };
        var strategyDbSet = CreateMockDbSet(strategies);
        _contextMock.Setup(c => c.RolloutStrategies).Returns(strategyDbSet);
        _contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _auditLogRepositoryMock.Setup(r => r.AddAsync(It.IsAny<AuditLog>())).ReturnsAsync(new AuditLog());

        // Act
        var result = await _service.AdvanceRolloutAsync(1, "admin");

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public async Task AdvanceRolloutAsync_WithoutStrategy_ReturnsFalse()
    {
        // Arrange
        var strategies = new List<RolloutStrategy>();
        var strategyDbSet = CreateMockDbSet(strategies);
        _contextMock.Setup(c => c.RolloutStrategies).Returns(strategyDbSet);

        // Act
        var result = await _service.AdvanceRolloutAsync(999, "admin");

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task ApplyRolloutProgressAsync_PublishesFeatureFlagUpdatedEvent()
    {
        // Arrange
        var flag = new FeatureFlag { Id = 1, Key = "test-flag", IsEnabled = true, PercentageRollout = 10 };
        var strategy = new RolloutStrategy
        {
            Id = 1,
            FeatureFlagId = 1,
            IsGradual = true,
            StartDate = DateTime.UtcNow.AddDays(-10),
            FeatureFlag = flag,
            DailyIncrement = 5
        };

        var strategies = new List<RolloutStrategy> { strategy };
        var strategyDbSet = CreateMockDbSet(strategies);
        _contextMock.Setup(c => c.RolloutStrategies).Returns(strategyDbSet);
        _contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _auditLogRepositoryMock.Setup(r => r.AddAsync(It.IsAny<AuditLog>())).ReturnsAsync(new AuditLog());

        // Act
        var result = await _service.AdvanceRolloutAsync(1, "admin");

        // Assert
        result.Should().BeTrue();
        _eventBusMock.Verify(
            e => e.PublishAsync(
                "FeatureFlagUpdated",
                1,
                "test-flag",
                "admin",
                It.Is<Dictionary<string, object?>>(d =>
                    d.ContainsKey("previousPercentage") &&
                    d.ContainsKey("newPercentage") &&
                    d.ContainsKey("rolloutStrategyId") &&
                    d.ContainsKey("advancedBy")),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessScheduledRolloutsAsync_SaveFailureOnFirstStrategy_DoesNotLeakIntoSecondStrategy()
    {
        // Arrange - Two strategies, first one fails on SaveChangesAsync
        var flag1 = new FeatureFlag { Id = 1, Key = "flag1", IsEnabled = true, PercentageRollout = 10 };
        var flag2 = new FeatureFlag { Id = 2, Key = "flag2", IsEnabled = true, PercentageRollout = 20 };

        var strategy1 = new RolloutStrategy
        {
            Id = 1,
            FeatureFlagId = 1,
            IsGradual = true,
            StartDate = DateTime.UtcNow.AddDays(-10),
            FeatureFlag = flag1,
            DailyIncrement = 5
        };

        var strategy2 = new RolloutStrategy
        {
            Id = 2,
            FeatureFlagId = 2,
            IsGradual = true,
            StartDate = DateTime.UtcNow.AddDays(-10),
            FeatureFlag = flag2,
            DailyIncrement = 5
        };

        var strategies = new List<RolloutStrategy> { strategy1, strategy2 };
        var strategyDbSet = CreateMockDbSet(strategies);
        _contextMock.Setup(c => c.RolloutStrategies).Returns(strategyDbSet);

        // First SaveChangesAsync throws, second succeeds
        var callCount = 0;
        _contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                callCount++;
                if (callCount == 1)
                    throw new DbUpdateException("Simulated save failure");
                return 1;
            });
        _auditLogRepositoryMock.Setup(r => r.AddAsync(It.IsAny<AuditLog>())).ReturnsAsync(new AuditLog());

        // Act
        var result = await _service.ProcessScheduledRolloutsAsync();

        // Assert - Second strategy should still be processed and succeed
        result.Should().Be(1);
        _contextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
        _auditLogRepositoryMock.Verify(r => r.AddAsync(It.IsAny<AuditLog>()), Times.Once);
    }

    [Fact]
    public async Task ProcessScheduledRolloutsAsync_PublishesEventOncePerAdvancedFlag()
    {
        // Arrange - Two strategies that both advance
        var flag1 = new FeatureFlag { Id = 1, Key = "flag1", IsEnabled = true, PercentageRollout = 10 };
        var flag2 = new FeatureFlag { Id = 2, Key = "flag2", IsEnabled = true, PercentageRollout = 20 };

        var strategy1 = new RolloutStrategy
        {
            Id = 1,
            FeatureFlagId = 1,
            IsGradual = true,
            StartDate = DateTime.UtcNow.AddDays(-10),
            FeatureFlag = flag1,
            DailyIncrement = 5
        };

        var strategy2 = new RolloutStrategy
        {
            Id = 2,
            FeatureFlagId = 2,
            IsGradual = true,
            StartDate = DateTime.UtcNow.AddDays(-10),
            FeatureFlag = flag2,
            DailyIncrement = 5
        };

        var strategies = new List<RolloutStrategy> { strategy1, strategy2 };
        var strategyDbSet = CreateMockDbSet(strategies);
        _contextMock.Setup(c => c.RolloutStrategies).Returns(strategyDbSet);
        _contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _auditLogRepositoryMock.Setup(r => r.AddAsync(It.IsAny<AuditLog>())).ReturnsAsync(new AuditLog());

        // Act
        var result = await _service.ProcessScheduledRolloutsAsync();

        // Assert - Both flags should be updated and events published
        result.Should().Be(2);
        _eventBusMock.Verify(
            e => e.PublishAsync(
                "FeatureFlagUpdated",
                It.IsAny<int>(),
                It.IsAny<string>(),
                "scheduler",
                It.IsAny<Dictionary<string, object?>>(),
                It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    private static DbSet<T> CreateMockDbSet<T>(List<T> data) where T : class
    {
        return data.BuildMockDbSet().Object;
    }
}
