#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Diagnostics;
using System.Reflection;
using FeatureFlags.Enums;
using FeatureFlags.Models;
using FluentAssertions;
using Xunit;

namespace FeatureFlags.Tests.Models;

/// <summary>
/// Unit tests for the diagnostic <see cref="RolloutStrategy.ToString"/> format and its debugger display.
/// </summary>
public sealed class RolloutStrategyTests
{
    [Fact]
    public void ToString_PercentageRollout_IncludesFlagKeyAsSalt()
    {
        var strategy = new RolloutStrategy
        {
            Type = RolloutType.Percentage,
            StartPercentage = 30,
            FeatureFlag = new FeatureFlag { Key = "checkout-v2" }
        };

        strategy.ToString().Should().Be("30% of users by userId, salt=checkout-v2");
    }

    [Fact]
    public void ToString_PercentageRolloutWithoutFlag_OmitsSalt()
    {
        var strategy = new RolloutStrategy { Type = RolloutType.Percentage, StartPercentage = 30 };

        strategy.ToString().Should().Be("30% of users by userId");
    }

    [Fact]
    public void ToString_PercentageRolloutWithoutStartPercentage_ReportsZero()
    {
        var strategy = new RolloutStrategy { Type = RolloutType.Percentage };

        strategy.ToString().Should().Be("0% of users by userId");
    }

    [Fact]
    public void ToString_NonPercentageRollout_KeepsTypeAndPercentage()
    {
        var strategy = new RolloutStrategy { Type = RolloutType.RulesBased, StartPercentage = 30 };

        strategy.ToString().Should().Be("RolloutStrategy { Type = RulesBased, Percentage = 30 }");
    }

    [Fact]
    public void ToString_NonPercentageRolloutWithoutPercentage_ReportsNull()
    {
        var strategy = new RolloutStrategy { Type = RolloutType.Full };

        strategy.ToString().Should().Be("RolloutStrategy { Type = Full, Percentage = null }");
    }

    [Fact]
    public void DebuggerDisplay_UsesToString()
    {
        var attribute = typeof(RolloutStrategy).GetCustomAttribute<DebuggerDisplayAttribute>();

        attribute.Should().NotBeNull();
        attribute!.Value.Should().Be("{ToString(),nq}");
    }

    [Fact]
    public void GetCurrentPercentage_FutureStartDate_ReturnsStartPercentage()
    {
        var strategy = new RolloutStrategy
        {
            Type = RolloutType.Percentage,
            IsGradual = true,
            StartPercentage = 10,
            EndPercentage = 100,
            DailyIncrement = 10,
            StartDate = DateTime.UtcNow.AddDays(3)
        };

        strategy.GetCurrentPercentage().Should().Be(10);
    }

    [Fact]
    public void GetCurrentPercentage_LargeElapsedTime_CapsAtEndPercentage()
    {
        var strategy = new RolloutStrategy
        {
            Type = RolloutType.Percentage,
            IsGradual = true,
            StartPercentage = 10,
            EndPercentage = 50,
            DailyIncrement = 10,
            StartDate = DateTime.UtcNow.AddDays(-100)
        };

        strategy.GetCurrentPercentage().Should().Be(50);
    }

    [Fact]
    public void GetCurrentPercentage_NonGradualStrategy_ReturnsStartPercentage()
    {
        var strategy = new RolloutStrategy
        {
            Type = RolloutType.Percentage,
            IsGradual = false,
            StartPercentage = 30,
            EndPercentage = 100,
            DailyIncrement = 10,
            StartDate = DateTime.UtcNow.AddDays(-10)
        };

        strategy.GetCurrentPercentage().Should().Be(30);
    }

    [Fact]
    public void GetCurrentPercentage_UnspecifiedKindStartDate_BehavesAsUtc()
    {
        var utcStart = DateTime.UtcNow.AddDays(-5);
        var unspecifiedStart = DateTime.SpecifyKind(utcStart, DateTimeKind.Unspecified);

        var utcStrategy = new RolloutStrategy
        {
            Type = RolloutType.Percentage,
            IsGradual = true,
            StartPercentage = 10,
            EndPercentage = 100,
            DailyIncrement = 10,
            StartDate = utcStart
        };

        var unspecifiedStrategy = new RolloutStrategy
        {
            Type = RolloutType.Percentage,
            IsGradual = true,
            StartPercentage = 10,
            EndPercentage = 100,
            DailyIncrement = 10,
            StartDate = unspecifiedStart
        };

        utcStrategy.GetCurrentPercentage().Should().Be(unspecifiedStrategy.GetCurrentPercentage());
    }

    [Fact]
    public void IsActive_FutureStartDate_ReturnsFalse()
    {
        var strategy = new RolloutStrategy
        {
            StartDate = DateTime.UtcNow.AddDays(1)
        };

        strategy.IsActive().Should().BeFalse();
    }

    [Fact]
    public void IsActive_UnspecifiedKindStartDate_BehavesAsUtc()
    {
        var utcStart = DateTime.UtcNow.AddDays(-1);
        var unspecifiedStart = DateTime.SpecifyKind(utcStart, DateTimeKind.Unspecified);

        var utcStrategy = new RolloutStrategy { StartDate = utcStart };
        var unspecifiedStrategy = new RolloutStrategy { StartDate = unspecifiedStart };

        utcStrategy.IsActive().Should().Be(unspecifiedStrategy.IsActive());
    }

    [Fact]
    public void GetRemainingDays_UnspecifiedKindEndDate_BehavesAsUtc()
    {
        var utcEnd = DateTime.UtcNow.AddDays(5);
        var unspecifiedEnd = DateTime.SpecifyKind(utcEnd, DateTimeKind.Unspecified);

        var utcStrategy = new RolloutStrategy { EndDate = utcEnd };
        var unspecifiedStrategy = new RolloutStrategy { EndDate = unspecifiedEnd };

        utcStrategy.GetRemainingDays().Should().Be(unspecifiedStrategy.GetRemainingDays());
    }
}
