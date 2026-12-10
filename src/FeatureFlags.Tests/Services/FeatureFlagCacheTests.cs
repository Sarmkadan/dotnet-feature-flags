#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using FeatureFlags.Caching;
using FeatureFlags.Configuration;
using FeatureFlags.Events;
using FeatureFlags.HealthChecks;
using FeatureFlags.Models;
using FeatureFlags.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace FeatureFlags.Tests.Services;

/// <summary>
/// Tests for <see cref="FeatureFlagCache"/> invalidation by ID, key and event, using a real
/// in-memory cache and a mocked <see cref="IFeatureFlagService"/>.
/// </summary>
public sealed class FeatureFlagCacheTests : IDisposable
{
    private const string FlagKey = "new-checkout";
    private const string OldFlagKey = "old-checkout";
    private const int FlagId = 42;

    private readonly Mock<IFeatureFlagService> _featureFlagServiceMock = new();
    private readonly Mock<IEventBus> _eventBusMock = new();
    private readonly InMemoryCacheService _cacheService;
    private readonly FeatureFlagCache _cache;

    public FeatureFlagCacheTests()
    {
        var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
        _cacheService = new InMemoryCacheService(loggerFactory.CreateLogger<InMemoryCacheService>());

        var options = Options.Create(new FeatureFlagOptions { EnableCache = true, CacheDurationMinutes = 5 });
        var refreshTracker = new FeatureStoreRefreshTracker(TimeProvider.System);

        _cache = new FeatureFlagCache(
            _featureFlagServiceMock.Object,
            _cacheService,
            _eventBusMock.Object,
            options,
            loggerFactory.CreateLogger<FeatureFlagCache>(),
            refreshTracker);
    }

    public void Dispose()
    {
        _cache.Dispose();
        _cacheService.Dispose();
    }

    [Fact]
    public async Task Invalidate_ById_EvictsCachedEntry_SoNextGetHitsService()
    {
        // Arrange
        SetupFlag(FlagKey, FlagId);
        await _cache.GetFeatureFlagByKeyAsync(FlagKey);

        // Act
        _cache.Invalidate(FlagId);
        await _cache.GetFeatureFlagByKeyAsync(FlagKey);

        // Assert
        _featureFlagServiceMock.Verify(s => s.GetFeatureFlagByKeyAsync(FlagKey), Times.Exactly(2));
    }

    [Fact]
    public async Task Invalidate_ById_EvictsEntryCachedUnderRenamedKey()
    {
        // Arrange: flag was cached under its old key, then renamed; the caller only knows the ID.
        SetupFlag(OldFlagKey, FlagId);
        await _cache.GetFeatureFlagByKeyAsync(OldFlagKey);

        // Act
        _cache.Invalidate(FlagId);

        // Assert
        Assert.Null(_cacheService.Get<FeatureFlag>("ff:flag:" + OldFlagKey));
    }

    [Fact]
    public async Task Invalidate_ById_UnknownId_DoesNotRemoveOtherEntries()
    {
        // Arrange
        SetupFlag(FlagKey, FlagId);
        await _cache.GetFeatureFlagByKeyAsync(FlagKey);

        // Act
        _cache.Invalidate(FlagId + 1);

        // Assert
        Assert.NotNull(_cacheService.Get<FeatureFlag>("ff:flag:" + FlagKey));
    }

    [Fact]
    public async Task HandleEventAsync_FlagUpdated_EvictsByKey_SoNextGetHitsService()
    {
        // Arrange
        SetupFlag(FlagKey, FlagId);
        await _cache.GetFeatureFlagByKeyAsync(FlagKey);

        // Act
        await _cache.HandleEventAsync(new FeatureFlagEvent
        {
            EventType = "FeatureFlagUpdated",
            FeatureFlagId = FlagId,
            FeatureFlagKey = FlagKey
        });
        await _cache.GetFeatureFlagByKeyAsync(FlagKey);

        // Assert
        _featureFlagServiceMock.Verify(s => s.GetFeatureFlagByKeyAsync(FlagKey), Times.Exactly(2));
    }

    [Fact]
    public async Task HandleEventAsync_FlagUpdated_WithRenamedKey_EvictsOldKeyEntry()
    {
        // Arrange: cached under the old key; the event carries the new key but the same ID.
        SetupFlag(OldFlagKey, FlagId);
        await _cache.GetFeatureFlagByKeyAsync(OldFlagKey);

        // Act
        await _cache.HandleEventAsync(new FeatureFlagEvent
        {
            EventType = "FeatureFlagUpdated",
            FeatureFlagId = FlagId,
            FeatureFlagKey = FlagKey
        });

        // Assert
        Assert.Null(_cacheService.Get<FeatureFlag>("ff:flag:" + OldFlagKey));
    }

    [Fact]
    public async Task HandleEventAsync_FlagUpdated_WithEmptyKey_EvictsById()
    {
        // Arrange
        SetupFlag(FlagKey, FlagId);
        await _cache.GetFeatureFlagByKeyAsync(FlagKey);

        // Act
        await _cache.HandleEventAsync(new FeatureFlagEvent
        {
            EventType = "FeatureFlagUpdated",
            FeatureFlagId = FlagId,
            FeatureFlagKey = string.Empty
        });

        // Assert
        Assert.Null(_cacheService.Get<FeatureFlag>("ff:flag:" + FlagKey));
    }

    [Fact]
    public async Task Clear_EmptiesIdMap_SoLaterIdInvalidationDoesNotTouchNewEntries()
    {
        // Arrange: cache flag, then clear everything.
        SetupFlag(FlagKey, FlagId);
        await _cache.GetFeatureFlagByKeyAsync(FlagKey);
        _cache.Clear();

        // Place an unrelated value under the flag's cache key. If the ID map had survived Clear,
        // Invalidate(FlagId) would remove it.
        _cacheService.Set("ff:flag:" + FlagKey, new FeatureFlag { Id = FlagId, Key = FlagKey });

        // Act
        _cache.Invalidate(FlagId);

        // Assert
        Assert.NotNull(_cacheService.Get<FeatureFlag>("ff:flag:" + FlagKey));
    }

    private void SetupFlag(string key, int id)
    {
        _featureFlagServiceMock
            .Setup(s => s.GetFeatureFlagByKeyAsync(key))
            .ReturnsAsync(new FeatureFlag { Id = id, Key = key });
    }
}
