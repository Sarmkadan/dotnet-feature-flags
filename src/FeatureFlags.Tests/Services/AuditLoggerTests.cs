#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Collections.Concurrent;
using FeatureFlags.Enums;
using FeatureFlags.Models;
using FeatureFlags.Repository;
using FeatureFlags.Services;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace FeatureFlags.Tests.Services;

public class AuditLoggerTests : IAsyncLifetime
{
    private readonly Mock<IAuditLogRepository> _repositoryMock = new();
    private readonly ConcurrentBag<AuditLog> _persisted = new();
    private ServiceProvider _provider = null!;
    private AuditLogger _logger = null!;

    public Task InitializeAsync()
    {
        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<AuditLog>()))
            .Returns<AuditLog>(entry =>
            {
                _persisted.Add(entry);
                return Task.FromResult(entry);
            });

        var services = new ServiceCollection();
        services.AddSingleton(_repositoryMock.Object);
        _provider = services.BuildServiceProvider();
        _logger = new AuditLogger(
            _provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<AuditLogger>.Instance);
        return _logger.StartAsync(CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        await _logger.StopAsync(CancellationToken.None);
        await _provider.DisposeAsync();
    }

    private static AuditLog CreateEntry(int featureFlagId = 1) => new()
    {
        FeatureFlagId = featureFlagId,
        Action = AuditAction.Updated,
        ChangedBy = "tester",
        ChangedAt = DateTime.UtcNow,
        Description = "test entry"
    };

    [Fact]
    public async Task LogAsync_PersistsEntryInBackground()
    {
        await _logger.LogAsync(CreateEntry(42));
        await _logger.FlushAsync();

        _persisted.Should().ContainSingle(e => e.FeatureFlagId == 42);
    }

    [Fact]
    public async Task FlushAsync_WaitsForAllPreviouslyQueuedEntries()
    {
        for (var i = 1; i <= 250; i++)
            await _logger.LogAsync(CreateEntry(i));

        await _logger.FlushAsync();

        _persisted.Should().HaveCount(250);
    }

    [Fact]
    public async Task FlushAsync_WithNothingQueued_CompletesImmediately()
    {
        var act = async () => await _logger.FlushAsync();

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task LogAsync_ReturnsBeforeEntryIsPersisted()
    {
        var gate = new TaskCompletionSource();
        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<AuditLog>()))
            .Returns<AuditLog>(async entry =>
            {
                await gate.Task;
                _persisted.Add(entry);
                return entry;
            });

        // Writer is blocked on the gate, but enqueueing must still complete
        var enqueue = _logger.LogAsync(CreateEntry()).AsTask();
        await enqueue.WaitAsync(TimeSpan.FromSeconds(5));

        _persisted.Should().BeEmpty();

        gate.SetResult();
        await _logger.FlushAsync();
        _persisted.Should().ContainSingle();
    }

    [Fact]
    public async Task StopAsync_DrainsQueuedEntriesBeforeReturning()
    {
        var gate = new TaskCompletionSource();
        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<AuditLog>()))
            .Returns<AuditLog>(async entry =>
            {
                await gate.Task;
                _persisted.Add(entry);
                return entry;
            });

        for (var i = 0; i < 20; i++)
            await _logger.LogAsync(CreateEntry(i));

        var stopping = _logger.StopAsync(CancellationToken.None);
        gate.SetResult();
        await stopping;

        _persisted.Should().HaveCount(20);
    }

    [Fact]
    public async Task LogAsync_AfterStop_Throws()
    {
        await _logger.StopAsync(CancellationToken.None);

        var act = async () => await _logger.LogAsync(CreateEntry());

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task FlushAsync_AfterStop_CompletesOnceDrained()
    {
        await _logger.LogAsync(CreateEntry(7));
        await _logger.StopAsync(CancellationToken.None);

        await _logger.FlushAsync();

        _persisted.Should().ContainSingle(e => e.FeatureFlagId == 7);
    }

    [Fact]
    public async Task WriteFailure_DoesNotStopWriter()
    {
        var calls = 0;
        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<AuditLog>()))
            .Returns<AuditLog>(entry =>
            {
                if (Interlocked.Increment(ref calls) == 1)
                    throw new InvalidOperationException("db down");

                _persisted.Add(entry);
                return Task.FromResult(entry);
            });

        await _logger.LogAsync(CreateEntry(1));
        await _logger.LogAsync(CreateEntry(2));
        await _logger.FlushAsync();

        _persisted.Should().ContainSingle(e => e.FeatureFlagId == 2);
    }

    [Fact]
    public void Constructor_NullScopeFactory_Throws()
    {
        var act = () => new AuditLogger(null!, NullLogger<AuditLogger>.Instance);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Constructor_NonPositiveCapacity_Throws()
    {
        var act = () => new AuditLogger(
            _provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<AuditLogger>.Instance,
            0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task LogAsync_NullEntry_Throws()
    {
        var act = async () => await _logger.LogAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
