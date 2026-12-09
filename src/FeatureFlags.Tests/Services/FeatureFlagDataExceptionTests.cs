#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Data;
using System.Linq.Expressions;
using FeatureFlags.Data;
using FeatureFlags.Exceptions;
using FeatureFlags.Models;
using FeatureFlags.Repository;
using FeatureFlags.Services;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace FeatureFlags.Tests.Services;

/// <summary>
/// Tests for FeatureFlagDataException error paths in the repository and service layers.
/// Verifies that EF Core persistence failures are properly caught and wrapped.
/// </summary>
public class FeatureFlagDataExceptionTests
{
    private readonly Mock<FeatureFlagDbContext> _mockContext;
    private readonly Mock<ILogger<FeatureFlagRepository>> _mockLogger;
    private readonly FeatureFlagRepository _repository;

    public FeatureFlagDataExceptionTests()
    {
        _mockContext = new Mock<FeatureFlagDbContext>();
        _mockLogger = new Mock<ILogger<FeatureFlagRepository>>();
        _repository = new FeatureFlagRepository(_mockContext.Object, _mockLogger.Object);
    }

    /// <summary>
    /// Verifies that DbUpdateConcurrencyException from EF Core is caught and rethrown as FeatureFlagDataException
    /// with the original exception preserved as InnerException.
    /// </summary>
    [Fact]
    public async Task AddAsync_WhenDbUpdateConcurrencyExceptionThrown_WrapsInFeatureFlagDataExceptionWithInnerException()
    {
        // Arrange
        var entity = new FeatureFlag
        {
            Key = "test-flag",
            DisplayName = "Test Flag",
            Description = "Test description",
            IsEnabled = true,
            RolloutType = Enums.RolloutType.Percentage,
            PercentageRollout = 50,
            CreatedBy = "test-user",
            UpdatedBy = "test-user"
        };

        var concurrencyException = new DbUpdateConcurrencyException("Concurrency conflict", new Exception("inner"));

        _mockContext.Setup(c => c.FeatureFlags.Add(entity)).Returns((Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<FeatureFlag>)null!);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(concurrencyException);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<FeatureFlagDataException>(() => _repository.AddAsync(entity));

        exception.Message.Should().Contain("Failed to add feature flag due to database error");
        exception.ErrorCode.Should().Be("DATA_ERROR");
        exception.InnerException.Should().BeSameAs(concurrencyException);
    }

    /// <summary>
    /// Verifies that DbUpdateConcurrencyException during UpdateAsync is caught and rethrown as FeatureFlagDataException
    /// with the original exception preserved as InnerException.
    /// </summary>
    [Fact]
    public async Task UpdateAsync_WhenDbUpdateConcurrencyExceptionThrown_WrapsInFeatureFlagDataExceptionWithInnerException()
    {
        // Arrange
        var entity = new FeatureFlag
        {
            Id = 1,
            Key = "test-flag",
            DisplayName = "Test Flag",
            Description = "Test description",
            IsEnabled = true,
            RolloutType = Enums.RolloutType.Percentage,
            PercentageRollout = 50,
            CreatedBy = "test-user",
            UpdatedBy = "test-user"
        };

        var concurrencyException = new DbUpdateConcurrencyException("Concurrency conflict", new Exception("inner"));

        _mockContext.Setup(c => c.FeatureFlags.Update(entity)).Returns((Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<FeatureFlag>)null!);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(concurrencyException);

        // Need to mock GetByIdAsync to return the entity so it passes the not-found check
        var mockSet = CreateMockDbSet(new List<FeatureFlag> { entity });
        _mockContext.Setup(c => c.FeatureFlags).Returns(mockSet.Object);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<FeatureFlagDataException>(() => _repository.UpdateAsync(entity));

        exception.Message.Should().Contain("Failed to update feature flag due to database error");
        exception.ErrorCode.Should().Be("DATA_ERROR");
        exception.InnerException.Should().BeSameAs(concurrencyException);
    }

    /// <summary>
    /// Verifies that DbUpdateConcurrencyException during DeleteAsync is caught and rethrown as FeatureFlagDataException
    /// with the original exception preserved as InnerException.
    /// </summary>
    [Fact]
    public async Task DeleteAsync_WhenDbUpdateConcurrencyExceptionThrown_WrapsInFeatureFlagDataExceptionWithInnerException()
    {
        // Arrange
        var entity = new FeatureFlag
        {
            Id = 1,
            Key = "test-flag",
            DisplayName = "Test Flag",
            Description = "Test description",
            IsEnabled = true,
            RolloutType = Enums.RolloutType.Percentage,
            PercentageRollout = 50,
            CreatedBy = "test-user",
            UpdatedBy = "test-user"
        };

        var concurrencyException = new DbUpdateConcurrencyException("Concurrency conflict", new Exception("inner"));

        _mockContext.Setup(c => c.FeatureFlags.Remove(entity)).Returns((Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<FeatureFlag>)null!);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(concurrencyException);

        var mockSet = CreateMockDbSet(new List<FeatureFlag> { entity });
        _mockContext.Setup(c => c.FeatureFlags).Returns(mockSet.Object);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<FeatureFlagDataException>(() => _repository.DeleteAsync(1));

        exception.Message.Should().Contain("Failed to delete feature flag due to database error");
        exception.ErrorCode.Should().Be("DATA_ERROR");
        exception.InnerException.Should().BeSameAs(concurrencyException);
    }

    /// <summary>
    /// Verifies that a unique-constraint violation (duplicate flag key) surfaces as FeatureFlagDataException
    /// rather than an unhandled SqlException leaking to API callers.
    /// </summary>
    [Fact]
    public async Task AddAsync_WhenUniqueConstraintViolationOccurs_WrapsInFeatureFlagDataException()
    {
        // Arrange
        var entity = new FeatureFlag
        {
            Key = "duplicate-key",
            DisplayName = "Test Flag",
            Description = "Test description",
            IsEnabled = true,
            RolloutType = Enums.RolloutType.Percentage,
            PercentageRollout = 50,
            CreatedBy = "test-user",
            UpdatedBy = "test-user"
        };

        // Simulate a SQL Server unique constraint violation via DbUpdateException with inner exception
        var innerException = new Exception("Violation of UNIQUE KEY constraint 'IX_FeatureFlags_Key'. Cannot insert duplicate key in object 'dbo.FeatureFlags'.");
        var dbUpdateException = new DbUpdateException("An error occurred while saving the entity changes", innerException);

        _mockContext.Setup(c => c.FeatureFlags.Add(entity)).Returns((Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<FeatureFlag>)null!);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(dbUpdateException);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<FeatureFlagDataException>(() => _repository.AddAsync(entity));

        exception.Message.Should().Contain("Failed to add feature flag due to database error");
        exception.ErrorCode.Should().Be("DATA_ERROR");
        exception.InnerException.Should().BeSameAs(dbUpdateException);
        exception.InnerException?.InnerException.Should().BeSameAs(innerException);
    }

    /// <summary>
    /// Verifies that a unique-constraint violation during UpdateAsync surfaces as FeatureFlagDataException.
    /// </summary>
    [Fact]
    public async Task UpdateAsync_WhenUniqueConstraintViolationOccurs_WrapsInFeatureFlagDataException()
    {
        // Arrange
        var entity = new FeatureFlag
        {
            Id = 1,
            Key = "duplicate-key",
            DisplayName = "Test Flag",
            Description = "Test description",
            IsEnabled = true,
            RolloutType = Enums.RolloutType.Percentage,
            PercentageRollout = 50,
            CreatedBy = "test-user",
            UpdatedBy = "test-user"
        };

        var innerException = new Exception("Cannot insert duplicate key row in object 'dbo.FeatureFlags' with unique index 'IX_FeatureFlags_Key'.");
        var dbUpdateException = new DbUpdateException("An error occurred while saving the entity changes", innerException);

        _mockContext.Setup(c => c.FeatureFlags.Update(entity)).Returns((Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<FeatureFlag>)null!);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(dbUpdateException);

        var mockSet = CreateMockDbSet(new List<FeatureFlag> { entity });
        _mockContext.Setup(c => c.FeatureFlags).Returns(mockSet.Object);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<FeatureFlagDataException>(() => _repository.UpdateAsync(entity));

        exception.Message.Should().Contain("Failed to update feature flag due to database error");
        exception.ErrorCode.Should().Be("DATA_ERROR");
        exception.InnerException.Should().BeSameAs(dbUpdateException);
    }

    /// <summary>
    /// Verifies that the exception message does not leak raw connection strings or SQL text
    /// from the underlying provider exception.
    /// </summary>
    [Fact]
    public async Task AddAsync_WhenSqlExceptionWithConnectionString_WrapsWithoutLeakingSensitiveData()
    {
        // Arrange
        var entity = new FeatureFlag
        {
            Key = "test-flag",
            DisplayName = "Test Flag",
            Description = "Test description",
            IsEnabled = true,
            RolloutType = Enums.RolloutType.Percentage,
            PercentageRollout = 50,
            CreatedBy = "test-user",
            UpdatedBy = "test-user"
        };

        // Create an inner exception that contains connection string info in its message
        var innerException = new Exception(
            "Cannot open database \"TestDB\" requested by the login. The login failed. Connection string: Server=tcp:myserver.database.windows.net,1433;Initial Catalog=TestDB;User ID=admin;Password=test-only-placeholder;Encrypt=True;TrustServerCertificate=False;");
        var dbUpdateException = new DbUpdateException("An error occurred while saving the entity changes", innerException);

        _mockContext.Setup(c => c.FeatureFlags.Add(entity)).Returns((Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<FeatureFlag>)null!);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(dbUpdateException);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<FeatureFlagDataException>(() => _repository.AddAsync(entity));

        // The exception message should not contain the connection string or password
        exception.Message.Should().NotContain("Server=tcp:myserver.database.windows.net");
        exception.Message.Should().NotContain("User ID=admin");
        exception.Message.Should().NotContain("Password=test-only-placeholder");
        exception.Message.Should().NotContain("Initial Catalog=TestDB");
        exception.Message.Should().Contain("Failed to add feature flag due to database error");
    }

    /// <summary>
    /// Verifies that the exception message does not leak raw SQL text from the underlying provider exception.
    /// </summary>
    [Fact]
    public async Task AddAsync_WhenSqlExceptionWithRawSql_WrapsWithoutLeakingSqlText()
    {
        // Arrange
        var entity = new FeatureFlag
        {
            Key = "test-flag",
            DisplayName = "Test Flag",
            Description = "Test description",
            IsEnabled = true,
            RolloutType = Enums.RolloutType.Percentage,
            PercentageRollout = 50,
            CreatedBy = "test-user",
            UpdatedBy = "test-user"
        };

        // Create an inner exception that contains raw SQL in its message
        var innerException = new Exception(
            "Violation of UNIQUE KEY constraint 'IX_FeatureFlags_Key'. Cannot insert duplicate key in object 'dbo.FeatureFlags'. The duplicate key value is (test-flag). The statement has been terminated. SQL: INSERT INTO [FeatureFlags] ([Key], [DisplayName], [Description], [IsEnabled], [RolloutType], [PercentageRollout], [CreatedBy], [UpdatedBy], [CreatedAt], [UpdatedAt]) VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p9);");
        var dbUpdateException = new DbUpdateException("An error occurred while saving the entity changes", innerException);

        _mockContext.Setup(c => c.FeatureFlags.Add(entity)).Returns((Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<FeatureFlag>)null!);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(dbUpdateException);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<FeatureFlagDataException>(() => _repository.AddAsync(entity));

        // The exception message should not contain the raw SQL statement
        exception.Message.Should().NotContain("INSERT INTO [FeatureFlags]");
        exception.Message.Should().NotContain("@p0");
        exception.Message.Should().NotContain("@p1");
        exception.Message.Should().Contain("Failed to add feature flag due to database error");
    }

    /// <summary>
    /// Verifies that a foreign key constraint violation surfaces as FeatureFlagDataException.
    /// </summary>
    [Fact]
    public async Task AddAsync_WhenForeignKeyConstraintViolationOccurs_WrapsInFeatureFlagDataException()
    {
        // Arrange
        var entity = new FeatureFlag
        {
            Key = "test-flag",
            DisplayName = "Test Flag",
            Description = "Test description",
            IsEnabled = true,
            RolloutType = Enums.RolloutType.Percentage,
            PercentageRollout = 50,
            CreatedBy = "non-existent-user",
            UpdatedBy = "non-existent-user"
        };

        // SQL Server foreign key violation
        var innerException = new Exception("The INSERT statement conflicted with the FOREIGN KEY constraint \"FK_FeatureFlags_Users_CreatedBy\". The conflict occurred in database \"TestDB\", table \"dbo.Users\", column 'Id'.");
        var dbUpdateException = new DbUpdateException("An error occurred while saving the entity changes", innerException);

        _mockContext.Setup(c => c.FeatureFlags.Add(entity)).Returns((Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<FeatureFlag>)null!);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(dbUpdateException);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<FeatureFlagDataException>(() => _repository.AddAsync(entity));

        exception.Message.Should().Contain("Failed to add feature flag due to database error");
        exception.ErrorCode.Should().Be("DATA_ERROR");
        exception.InnerException.Should().BeSameAs(dbUpdateException);
    }

    /// <summary>
    /// Verifies that a general DbUpdateException (non-concurrency, non-constraint) is wrapped in FeatureFlagDataException.
    /// </summary>
    [Fact]
    public async Task AddAsync_WhenGeneralDbUpdateExceptionThrown_WrapsInFeatureFlagDataException()
    {
        // Arrange
        var entity = new FeatureFlag
        {
            Key = "test-flag",
            DisplayName = "Test Flag",
            Description = "Test description",
            IsEnabled = true,
            RolloutType = Enums.RolloutType.Percentage,
            PercentageRollout = 50,
            CreatedBy = "test-user",
            UpdatedBy = "test-user"
        };

        var dbUpdateException = new DbUpdateException("An error occurred while saving the entity changes", new Exception("Generic database error"));

        _mockContext.Setup(c => c.FeatureFlags.Add(entity)).Returns((Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<FeatureFlag>)null!);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(dbUpdateException);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<FeatureFlagDataException>(() => _repository.AddAsync(entity));

        exception.Message.Should().Contain("Failed to add feature flag due to database error");
        exception.ErrorCode.Should().Be("DATA_ERROR");
        exception.InnerException.Should().BeSameAs(dbUpdateException);
    }

    /// <summary>
    /// Verifies that unexpected exceptions (not FeatureFlagException) are wrapped in FeatureFlagDataException.
    /// </summary>
    [Fact]
    public async Task AddAsync_WhenUnexpectedExceptionThrown_WrapsInFeatureFlagDataException()
    {
        // Arrange
        var entity = new FeatureFlag
        {
            Key = "test-flag",
            DisplayName = "Test Flag",
            Description = "Test description",
            IsEnabled = true,
            RolloutType = Enums.RolloutType.Percentage,
            PercentageRollout = 50,
            CreatedBy = "test-user",
            UpdatedBy = "test-user"
        };

        var unexpectedException = new InvalidOperationException("Unexpected error");

        _mockContext.Setup(c => c.FeatureFlags.Add(entity)).Returns((Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<FeatureFlag>)null!);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(unexpectedException);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<FeatureFlagDataException>(() => _repository.AddAsync(entity));

        exception.Message.Should().Contain("Failed to add feature flag");
        exception.ErrorCode.Should().Be("DATA_ERROR");
        exception.InnerException.Should().BeSameAs(unexpectedException);
    }

    /// <summary>
    /// Verifies that FeatureFlagException derivatives are NOT wrapped and bubble up as-is.
    /// </summary>
    [Fact]
    public async Task AddAsync_WhenFeatureFlagExceptionThrown_BubblesUpUnwrapped()
    {
        // Arrange
        var entity = new FeatureFlag
        {
            Key = "test-flag",
            DisplayName = "Test Flag",
            Description = "Test description",
            IsEnabled = true,
            RolloutType = Enums.RolloutType.Percentage,
            PercentageRollout = 50,
            CreatedBy = "test-user",
            UpdatedBy = "test-user"
        };

        var featureFlagException = new InvalidFeatureFlagException("Invalid configuration");

        _mockContext.Setup(c => c.FeatureFlags.Add(entity)).Returns((Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<FeatureFlag>)null!);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(featureFlagException);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<InvalidFeatureFlagException>(() => _repository.AddAsync(entity));

        exception.Should().BeSameAs(featureFlagException);
    }

    /// <summary>
    /// Verifies that the FeatureFlagDataException constructor properly sets the inner exception.
    /// </summary>
    [Fact]
    public void FeatureFlagDataException_Constructor_WithInnerException_SetsInnerException()
    {
        // Arrange
        var message = "Database error";
        var innerException = new DbUpdateConcurrencyException("Concurrency conflict");

        // Act
        var exception = new FeatureFlagDataException(message, innerException);

        // Assert
        exception.Message.Should().Be(message);
        exception.ErrorCode.Should().Be("DATA_ERROR");
        exception.InnerException.Should().BeSameAs(innerException);
    }

    /// <summary>
    /// Verifies that the FeatureFlagDataException constructor without inner exception works correctly.
    /// </summary>
    [Fact]
    public void FeatureFlagDataException_Constructor_WithoutInnerException_SetsErrorCode()
    {
        // Arrange
        var message = "Database error";

        // Act
        var exception = new FeatureFlagDataException(message);

        // Assert
        exception.Message.Should().Be(message);
        exception.ErrorCode.Should().Be("DATA_ERROR");
        exception.InnerException.Should().BeNull();
    }

    /// <summary>
    /// Verifies that AuditLogRepository wraps database errors in FeatureFlagDataException.
    /// </summary>
    [Fact]
    public async Task AuditLogRepository_AddAsync_WhenDbUpdateExceptionThrown_WrapsInFeatureFlagDataException()
    {
        // Arrange
        var mockContext = new Mock<FeatureFlagDbContext>();
        var mockLogger = new Mock<ILogger<AuditLogRepository>>();
        var repository = new AuditLogRepository(mockContext.Object, mockLogger.Object);

        var entity = new AuditLog
        {
            FeatureFlagId = 1,
            Action = Enums.AuditAction.Created,
            ChangedBy = "test-user",
            ChangedAt = DateTime.UtcNow,
            OldValue = "",
            NewValue = "test",
            Description = "Test audit log"
        };

        var dbUpdateException = new DbUpdateException("Database error", new Exception("inner"));

        mockContext.Setup(c => c.AuditLogs.Add(entity)).Returns((Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<AuditLog>)null!);
        mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(dbUpdateException);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<FeatureFlagDataException>(() => repository.AddAsync(entity));

        exception.Message.Should().Contain("Failed to add audit log");
        exception.ErrorCode.Should().Be("DATA_ERROR");
        exception.InnerException.Should().BeSameAs(dbUpdateException);
    }

    /// <summary>
    /// Verifies that FeatureFlagService wraps unexpected exceptions in FeatureFlagDataException.
    /// </summary>
    [Fact]
    public async Task FeatureFlagService_IsEnabledAsync_WhenUnexpectedExceptionThrown_WrapsInFeatureFlagDataException()
    {
        // Arrange
        var mockRepo = new Mock<IFeatureFlagRepository>();
        var mockAuditRepo = new Mock<IAuditLogRepository>();
        var mockRuleService = new Mock<IRuleEvaluationService>();
        var mockPercentageService = new Mock<IPercentageRolloutService>();
        var mockEvalLogService = new Mock<IFlagEvaluationLogService>();
        var mockLogger = new Mock<ILogger<FeatureFlagService>>();
        var mockOptions = new Mock<Microsoft.Extensions.Options.IOptions<FeatureFlags.Configuration.FeatureFlagOptions>>();
        mockOptions.Setup(o => o.Value).Returns(new FeatureFlags.Configuration.FeatureFlagOptions());

        var service = new FeatureFlagService(
            mockRepo.Object,
            mockAuditRepo.Object,
            mockRuleService.Object,
            mockPercentageService.Object,
            mockEvalLogService.Object,
            mockOptions.Object,
            mockLogger.Object);

        var userContext = new UserContext { UserId = "test-user", Email = "test@example.com" };
        userContext.EnsureValid();

        mockRepo.Setup(r => r.GetByKeyAsync("test-flag"))
            .ThrowsAsync(new InvalidOperationException("Unexpected error"));

        // Act & Assert
        var exception = await Assert.ThrowsAsync<FeatureFlagDataException>(() => service.IsEnabledAsync("test-flag", userContext));

        exception.Message.Should().Contain("Failed to evaluate feature flag");
        exception.ErrorCode.Should().Be("DATA_ERROR");
        exception.InnerException.Should().BeOfType<InvalidOperationException>();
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

    internal class TestAsyncQueryProvider<TEntity> : IAsyncQueryProvider
    {
        private readonly IQueryProvider _inner;

        internal TestAsyncQueryProvider(IQueryProvider inner)
        {
            _inner = inner;
        }

        public IQueryable CreateQuery(Expression expression)
        {
            return new TestAsyncEnumerable<TEntity>(expression);
        }

        public IQueryable<TElement> CreateQuery<TElement>(Expression expression)
        {
            return new TestAsyncEnumerable<TElement>(expression);
        }

        public object? Execute(Expression expression)
        {
            return _inner.Execute(expression);
        }

        public TResult Execute<TResult>(Expression expression)
        {
            return _inner.Execute<TResult>(expression);
        }

        public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
        {
            var expectedResultType = typeof(TResult).GetGenericArguments()[0];
            var executionResult = typeof(IQueryProvider)
                .GetMethod(
                    name: nameof(IQueryProvider.Execute),
                    genericParameterCount: 1,
                    types: new[] { typeof(Expression) })!
                .MakeGenericMethod(expectedResultType)
                .Invoke(this, new[] { expression });

            return (TResult)typeof(Task).GetMethod(nameof(Task.FromResult))!
                .MakeGenericMethod(expectedResultType)
                .Invoke(null, new[] { executionResult })!;
        }
    }

    internal class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
    {
        public TestAsyncEnumerable(IEnumerable<T> enumerable)
            : base(enumerable)
        {
        }

        public TestAsyncEnumerable(Expression expression)
            : base(expression)
        {
        }

        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        {
            return new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
        }

        IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);
    }

    internal class TestAsyncEnumerator<T> : IAsyncEnumerator<T>
    {
        private readonly IEnumerator<T> _inner;

        public TestAsyncEnumerator(IEnumerator<T> inner)
        {
            _inner = inner;
        }

        public ValueTask DisposeAsync()
        {
            _inner.Dispose();
            return ValueTask.CompletedTask;
        }

        public T Current => _inner.Current;

        public ValueTask<bool> MoveNextAsync()
        {
            return ValueTask.FromResult(_inner.MoveNext());
        }
    }

}