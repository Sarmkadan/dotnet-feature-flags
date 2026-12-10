#nullable enable

using System.Linq.Expressions;
using FeatureFlags.Data;
using FeatureFlags.Models;
using FeatureFlags.Repository;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace FeatureFlags.Tests;

public class AuditLogRepositoryTests
{
    private readonly Mock<FeatureFlagDbContext> _mockContext;
    private readonly Mock<ILogger<AuditLogRepository>> _mockLogger;
    private readonly AuditLogRepository _repository;
    private readonly List<AuditLog> _testLogs;

    public AuditLogRepositoryTests()
    {
        _mockContext = new Mock<FeatureFlagDbContext>();
        _mockLogger = new Mock<ILogger<AuditLogRepository>>();
        _repository = new AuditLogRepository(_mockContext.Object, _mockLogger.Object);

        var baseTime = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        _testLogs = new List<AuditLog>
        {
            new AuditLog
            {
                Id = 1,
                FeatureFlagId = 10,
                Action = Enums.AuditAction.Created,
                ChangedBy = "user1",
                ChangedAt = baseTime.AddDays(2),
                OldValue = "",
                NewValue = "enabled",
                Description = "Feature flag created"
            },
            new AuditLog
            {
                Id = 2,
                FeatureFlagId = 10,
                Action = Enums.AuditAction.Enabled,
                ChangedBy = "user1",
                ChangedAt = baseTime.AddDays(1),
                OldValue = "disabled",
                NewValue = "enabled",
                Description = "Feature flag enabled"
            },
            new AuditLog
            {
                Id = 3,
                FeatureFlagId = 20,
                Action = Enums.AuditAction.Updated,
                ChangedBy = "user2",
                ChangedAt = baseTime,
                OldValue = "50",
                NewValue = "75",
                Description = "Rollout percentage changed"
            }
        };
    }

    [Fact]
    public async Task GetByIdAsync_WithExistingId_ReturnsAuditLog()
    {
        // Arrange
        var expectedLog = _testLogs[0];
        var mockSet = CreateMockDbSet(new List<AuditLog> { expectedLog });
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetByIdAsync(1);

        // Assert
        result.Should().NotBeNull();
        result.Should().BeEquivalentTo(expectedLog);
    }

    [Fact]
    public async Task GetByIdAsync_WithNonExistingId_ReturnsNull()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetByIdAsync(999);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task GetAllAsync_WithLogs_ReturnsAllLogsOrderedByDateDescending()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetAllAsync();

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(3);
        result.Should().BeInDescendingOrder(l => l.ChangedAt);
    }

    [Fact]
    public async Task GetAllAsync_WithNoLogs_ReturnsEmptyCollection()
    {
        // Arrange
        var mockSet = CreateMockDbSet(new List<AuditLog>());
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetAllAsync();

        // Assert
        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetByFeatureFlagIdAsync_WithExistingId_ReturnsLogsForFlag()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetByFeatureFlagIdAsync(10);

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(2);
        result.Should().AllSatisfy(l => l.FeatureFlagId.Should().Be(10));
        result.Should().BeInDescendingOrder(l => l.ChangedAt);
    }

    [Fact]
    public async Task GetByFeatureFlagIdAsync_WithNonExistingId_ReturnsEmptyCollection()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetByFeatureFlagIdAsync(999);

        // Assert
        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetByFeatureFlagIdAsync_WithZeroId_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByFeatureFlagIdAsync(0));
    }

    [Fact]
    public async Task GetByFeatureFlagIdAsync_WithNegativeId_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByFeatureFlagIdAsync(-1));
    }

    [Fact]
    public async Task GetByChangedByAsync_WithExistingUser_ReturnsLogsForUser()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetByChangedByAsync("user1");

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(2);
        result.Should().AllSatisfy(l => l.ChangedBy.Should().Be("user1"));
        result.Should().BeInDescendingOrder(l => l.ChangedAt);
    }

    [Fact]
    public async Task GetByChangedByAsync_WithNonExistingUser_ReturnsEmptyCollection()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetByChangedByAsync("non-existing-user");

        // Assert
        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetByChangedByAsync_WithNullUser_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByChangedByAsync(null!));
    }

    [Fact]
    public async Task GetByChangedByAsync_WithEmptyUser_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByChangedByAsync(""));
    }

    [Fact]
    public async Task GetByChangedByAsync_WithWhitespaceUser_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByChangedByAsync("   "));
    }

    [Fact]
    public async Task GetSinceAsync_WithRecentDate_ReturnsLogsSinceDate()
    {
        // Arrange
        var cutoffDate = new DateTime(2026, 1, 2, 12, 0, 0, DateTimeKind.Utc);
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetSinceAsync(cutoffDate);

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(2);
        result.Should().AllSatisfy(l => l.ChangedAt.Should().BeOnOrAfter(cutoffDate));
        result.Should().BeInDescendingOrder(l => l.ChangedAt);
    }

    [Fact]
    public async Task GetSinceAsync_WithOldDate_ReturnsAllLogs()
    {
        // Arrange
        var cutoffDate = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetSinceAsync(cutoffDate);

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(3);
    }

    [Fact]
    public async Task GetSinceAsync_WithFutureDate_ReturnsEmptyCollection()
    {
        // Arrange
        var cutoffDate = new DateTime(2026, 1, 4, 12, 0, 0, DateTimeKind.Utc);
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetSinceAsync(cutoffDate);

        // Assert
        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetPagedAsync_WithValidParameters_ReturnsCorrectPage()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetPagedAsync(1, 2);

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(2);
        result.Should().BeInDescendingOrder(l => l.ChangedAt);
    }

    [Fact]
    public async Task GetPagedAsync_WithPageTwo_ReturnsSecondPage()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetPagedAsync(2, 1);

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(1);
        result.First().Id.Should().Be(2);
    }

    [Fact]
    public async Task GetPagedAsync_WithPageNumberLessThanOne_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetPagedAsync(0, 10));
    }

    [Fact]
    public async Task GetPagedAsync_WithPageSizeLessThanOne_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetPagedAsync(1, 0));
    }

    [Fact]
    public async Task GetPagedAsync_WithPageSizeExceedingMax_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetPagedAsync(1, 1001));
    }

    [Fact]
    public async Task GetPagedAsync_WithPageSizeLargerThanCollection_ReturnsAllItems()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetPagedAsync(1, 100);

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(3);
    }

    [Fact]
    public async Task GetByFeatureFlagIdPagedAsync_WithValidParameters_ReturnsCorrectPage()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetByFeatureFlagIdPagedAsync(10, 1, 2);

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(2);
        result.Should().AllSatisfy(l => l.FeatureFlagId.Should().Be(10));
        result.Should().BeInDescendingOrder(l => l.ChangedAt);
    }

    [Fact]
    public async Task GetByFeatureFlagIdPagedAsync_WithPageTwo_ReturnsSecondPage()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetByFeatureFlagIdPagedAsync(10, 2, 1);

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(1);
        result.First().Id.Should().Be(2);
    }

    [Fact]
    public async Task GetByFeatureFlagIdPagedAsync_WithZeroFeatureFlagId_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByFeatureFlagIdPagedAsync(0, 1, 10));
    }

    [Fact]
    public async Task GetByFeatureFlagIdPagedAsync_WithNegativeFeatureFlagId_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByFeatureFlagIdPagedAsync(-1, 1, 10));
    }

    [Fact]
    public async Task GetByFeatureFlagIdPagedAsync_WithPageNumberLessThanOne_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByFeatureFlagIdPagedAsync(10, 0, 10));
    }

    [Fact]
    public async Task GetByFeatureFlagIdPagedAsync_WithPageSizeLessThanOne_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByFeatureFlagIdPagedAsync(10, 1, 0));
    }

    [Fact]
    public async Task GetByFeatureFlagIdPagedAsync_WithPageSizeExceedingMax_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByFeatureFlagIdPagedAsync(10, 1, 1001));
    }

    [Fact]
    public async Task GetCountByFeatureFlagIdAsync_WithExistingId_ReturnsCorrectCount()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetCountByFeatureFlagIdAsync(10);

        // Assert
        result.Should().Be(2);
    }

    [Fact]
    public async Task GetCountByFeatureFlagIdAsync_WithNonExistingId_ReturnsZero()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetCountByFeatureFlagIdAsync(999);

        // Assert
        result.Should().Be(0);
    }

    [Fact]
    public async Task GetCountByFeatureFlagIdAsync_WithZeroId_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetCountByFeatureFlagIdAsync(0));
    }

    [Fact]
    public async Task GetCountByFeatureFlagIdAsync_WithNegativeId_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetCountByFeatureFlagIdAsync(-1));
    }

    [Fact]
    public async Task GetLastChangeAsync_WithExistingId_ReturnsLatestLog()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetLastChangeAsync(10);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(1);
        result.FeatureFlagId.Should().Be(10);
    }

    [Fact]
    public async Task GetLastChangeAsync_WithNonExistingId_ReturnsNull()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetLastChangeAsync(999);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task GetLastChangeAsync_WithZeroId_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetLastChangeAsync(0));
    }

    [Fact]
    public async Task GetLastChangeAsync_WithNegativeId_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetLastChangeAsync(-1));
    }

    [Fact]
    public async Task GetChangesInRangeAsync_WithValidRange_ReturnsLogsInRange()
    {
        // Arrange
        var startDate = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var endDate = new DateTime(2026, 1, 3, 12, 0, 0, DateTimeKind.Utc);
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetChangesInRangeAsync(startDate, endDate);

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(3);
        result.Should().AllSatisfy(l => l.ChangedAt.Should().BeOnOrAfter(startDate).And.BeOnOrBefore(endDate));
        result.Should().BeInDescendingOrder(l => l.ChangedAt);
    }

    [Fact]
    public async Task GetChangesInRangeAsync_WithStartAfterEnd_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _repository.GetChangesInRangeAsync(
                new DateTime(2026, 1, 3, 12, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 1, 2, 12, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public async Task GetChangesInRangeAsync_WithNoLogsInRange_ReturnsEmptyCollection()
    {
        // Arrange
        var startDate = new DateTime(2026, 1, 4, 12, 0, 0, DateTimeKind.Utc);
        var endDate = new DateTime(2026, 1, 5, 12, 0, 0, DateTimeKind.Utc);
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetChangesInRangeAsync(startDate, endDate);

        // Assert
        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetByActionAsync_WithExistingAction_ReturnsLogsForAction()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetByActionAsync("Created");

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(1);
        result.First().Action.Should().Be(Enums.AuditAction.Created);
        result.Should().BeInDescendingOrder(l => l.ChangedAt);
    }

    [Fact]
    public async Task GetByActionAsync_WithNonExistingAction_ReturnsEmptyCollection()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetByActionAsync("NonExistentAction");

        // Assert
        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetByActionAsync_WithNullAction_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByActionAsync(null!));
    }

    [Fact]
    public async Task GetByActionAsync_WithEmptyAction_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByActionAsync(""));
    }

    [Fact]
    public async Task GetByActionAsync_WithWhitespaceAction_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByActionAsync("   "));
    }

    [Fact]
    public async Task ExistsAsync_WithExistingId_ReturnsTrue()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.ExistsAsync(1);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public async Task ExistsAsync_WithNonExistingId_ReturnsFalse()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.ExistsAsync(999);

        // Assert
        result.Should().BeFalse();
    }

    private Mock<DbSet<T>> CreateMockDbSet<T>(IEnumerable<T> data) where T : class
    {
        var queryable = data.AsQueryable();
        var mockSet = new Mock<DbSet<T>>();
        mockSet.As<IAsyncEnumerable<T>>()
            .Setup(m => m.GetAsyncEnumerator(It.IsAny<CancellationToken>()))
            .Returns(new TestAsyncEnumerator<T>(queryable.GetEnumerator()));
        mockSet.As<IQueryable<T>>()
            .Setup(m => m.Provider)
            .Returns(new TestAsyncQueryProvider<T>(queryable.Provider));
        mockSet.As<IQueryable<T>>()
            .Setup(m => m.Expression).Returns(queryable.Expression);
        mockSet.As<IQueryable<T>>()
            .Setup(m => m.ElementType).Returns(queryable.ElementType);
        return mockSet;
    }
}