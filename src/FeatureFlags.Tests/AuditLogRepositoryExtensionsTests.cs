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

public class AuditLogRepositoryExtensionsTests
{
    private readonly Mock<FeatureFlagDbContext> _mockContext;
    private readonly Mock<ILogger<AuditLogRepository>> _mockLogger;
    private readonly AuditLogRepository _repository;
    private readonly List<AuditLog> _testLogs;

    public AuditLogRepositoryExtensionsTests()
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
    public async Task GetMostRecentAsync_ValidId_ReturnsMostRecentLog()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetMostRecentAsync(10);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(1);
        result.FeatureFlagId.Should().Be(10);
    }

    [Fact]
    public async Task GetMostRecentAsync_NonExistingId_ReturnsNull()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetMostRecentAsync(999);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task GetMostRecentAsync_ZeroId_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetMostRecentAsync(0));
    }

    [Fact]
    public async Task GetMostRecentAsync_NegativeId_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetMostRecentAsync(-1));
    }

    [Fact]
    public async Task GetByActionAsync_ValidAction_ReturnsLogs()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetByActionAsync(Enums.AuditAction.Created);

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(1);
        result.First().Action.Should().Be(Enums.AuditAction.Created);
    }

    [Fact]
    public async Task GetByActionAsync_NullAction_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByActionAsync(null!));
    }

    [Fact]
    public async Task GetByActionAsync_EmptyAction_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByActionAsync(""));
    }

    [Fact]
    public async Task GetByUserInRangeAsync_ValidRange_ReturnsLogs()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetByUserInRangeAsync("user1", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 1, 3, 23, 59, 59, DateTimeKind.Utc));

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(2);
        result.Should().AllSatisfy(l => l.ChangedBy.Should().Be("user1"));
    }

    [Fact]
    public async Task GetByUserInRangeAsync_StartAfterEnd_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByUserInRangeAsync("user1", new DateTime(2026, 1, 3), new DateTime(2026, 1, 1)));
    }

    [Fact]
    public async Task GetByUserInRangeAsync_NullUser_ThrowsArgumentNullException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(() => _repository.GetByUserInRangeAsync(null!, new DateTime(2026, 1, 1), new DateTime(2026, 1, 3)));
    }

    [Fact]
    public async Task GetByUserInRangeAsync_EmptyUser_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByUserInRangeAsync("", new DateTime(2026, 1, 1), new DateTime(2026, 1, 3)));
    }

    [Fact]
    public async Task GetTotalCountAsync_ThrowsArgumentException_DueToZeroIdBug()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act & Assert - Extension method passes 0 to GetCountByFeatureFlagIdAsync which requires positive ID
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetTotalCountAsync());
    }

    [Fact]
    public async Task GetByFeatureFlagIdsAsync_ValidIds_ReturnsLogs()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetByFeatureFlagIdsAsync(new[] { 10, 20 });

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(3);
        result.Should().AllSatisfy(l => new[] { 10, 20 }.Should().Contain(l.FeatureFlagId));
    }

    [Fact]
    public async Task GetByFeatureFlagIdsAsync_EmptyCollection_ReturnsEmpty()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetByFeatureFlagIdsAsync(new int[0]);

        // Assert
        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetByFeatureFlagIdsAsync_NullIds_ThrowsArgumentNullException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(() => _repository.GetByFeatureFlagIdsAsync(null!));
    }

    [Fact]
    public async Task GetByFeatureFlagIdsAsync_WithNegativeId_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetByFeatureFlagIdsAsync(new[] { -1, 10 }));
    }

    [Fact]
    public async Task GetWithDetailsAsync_ValidId_ReturnsLogs()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetWithDetailsAsync(10);

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(2);
        result.Should().AllSatisfy(l => l.FeatureFlagId.Should().Be(10));
    }

    [Fact]
    public async Task GetWithDetailsAsync_NonExistingId_ReturnsEmpty()
    {
        // Arrange
        var mockSet = CreateMockDbSet(_testLogs);
        _mockContext.Setup(c => c.AuditLogs).Returns(mockSet.Object);

        // Act
        var result = await _repository.GetWithDetailsAsync(999);

        // Assert
        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetWithDetailsAsync_ZeroId_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _repository.GetWithDetailsAsync(0));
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