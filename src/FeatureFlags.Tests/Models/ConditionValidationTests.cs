#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System;
using FeatureFlags.Enums;
using FeatureFlags.Models;
using FluentAssertions;
using Xunit;

namespace FeatureFlags.Tests.Models;

/// <summary>
/// Unit tests for <see cref="ConditionValidation"/> guards and their use in <see cref="Condition.Evaluate"/>.
/// </summary>
public sealed class ConditionValidationTests
{
    private static Condition CreateCondition(
        string? attributeName = "country",
        ConditionOperator op = ConditionOperator.Equals,
        string? expectedValue = "US")
    {
        return new Condition
        {
            AttributeName = attributeName!,
            Operator = op,
            ExpectedValue = expectedValue!
        };
    }

    [Fact]
    public void EnsureValid_NullCondition_ThrowsArgumentNullException()
    {
        // Arrange
        Condition? condition = null;

        // Act
        Action act = () => condition!.EnsureValid();

        // Assert
        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void EnsureValid_BlankAttributeName_ThrowsArgumentException(string? attributeName)
    {
        // Arrange
        var condition = CreateCondition(attributeName: attributeName);

        // Act
        Action act = () => condition.EnsureValid();

        // Assert
        act.Should().Throw<ArgumentException>()
            .WithMessage("*AttributeName*cannot be null, empty, or whitespace*");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(8)]
    [InlineData(99)]
    public void EnsureValid_UnsupportedOperator_ThrowsArgumentException(int rawOperator)
    {
        // Arrange
        var condition = CreateCondition(op: (ConditionOperator)rawOperator);

        // Act
        Action act = () => condition.EnsureValid();

        // Assert
        act.Should().Throw<ArgumentException>()
            .WithMessage($"*Unsupported condition operator '{rawOperator}'*");
    }

    [Theory]
    [InlineData(ConditionOperator.GreaterThan, "abc")]
    [InlineData(ConditionOperator.GreaterThan, "")]
    [InlineData(ConditionOperator.GreaterThan, "25 years")]
    [InlineData(ConditionOperator.GreaterThan, "NaN")]
    [InlineData(ConditionOperator.GreaterThan, "Infinity")]
    [InlineData(ConditionOperator.LessThan, "old")]
    [InlineData(ConditionOperator.LessThan, "1,000")]
    [InlineData(ConditionOperator.LessThan, "-Infinity")]
    public void EnsureValid_NumericOperatorWithNonNumericValue_ThrowsArgumentException(
        ConditionOperator op,
        string expectedValue)
    {
        // Arrange
        var condition = CreateCondition(op: op, expectedValue: expectedValue);

        // Act
        Action act = () => condition.EnsureValid();

        // Assert
        act.Should().Throw<ArgumentException>()
            .WithMessage($"*Operator {op} requires a finite numeric ExpectedValue*");
    }

    [Theory]
    [InlineData(ConditionOperator.GreaterThan, "30")]
    [InlineData(ConditionOperator.GreaterThan, "19.99")]
    [InlineData(ConditionOperator.LessThan, "-5")]
    [InlineData(ConditionOperator.LessThan, "1e3")]
    public void EnsureValid_NumericOperatorWithNumericValue_DoesNotThrow(ConditionOperator op, string expectedValue)
    {
        // Arrange
        var condition = CreateCondition(op: op, expectedValue: expectedValue);

        // Act
        Action act = () => condition.EnsureValid();

        // Assert
        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(ConditionOperator.Equals, "anything")]
    [InlineData(ConditionOperator.NotEquals, "anything")]
    [InlineData(ConditionOperator.Contains, "anything")]
    [InlineData(ConditionOperator.StartsWith, "anything")]
    [InlineData(ConditionOperator.EndsWith, "anything")]
    [InlineData(ConditionOperator.In, "a,b,c")]
    public void EnsureValid_NonNumericOperatorWithTextValue_DoesNotThrow(ConditionOperator op, string expectedValue)
    {
        // Arrange
        var condition = CreateCondition(op: op, expectedValue: expectedValue);

        // Act
        Action act = () => condition.EnsureValid();

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public void Evaluate_BlankAttributeName_ThrowsArgumentException()
    {
        // Arrange
        var condition = CreateCondition(attributeName: "  ");

        // Act
        Action act = () => condition.Evaluate("US");

        // Assert
        act.Should().Throw<ArgumentException>().WithMessage("*AttributeName*");
    }

    [Fact]
    public void Evaluate_UnsupportedOperator_ThrowsArgumentException()
    {
        // Arrange
        var condition = CreateCondition(op: (ConditionOperator)42);

        // Act
        Action act = () => condition.Evaluate("US");

        // Assert
        act.Should().Throw<ArgumentException>().WithMessage("*Unsupported condition operator*");
    }

    [Fact]
    public void Evaluate_NumericOperatorWithNonNumericExpectedValue_ThrowsArgumentException()
    {
        // Arrange
        var condition = CreateCondition(op: ConditionOperator.GreaterThan, expectedValue: "thirty");

        // Act
        Action act = () => condition.Evaluate("45");

        // Assert
        act.Should().Throw<ArgumentException>().WithMessage("*finite numeric ExpectedValue*");
    }

    [Fact]
    public void Evaluate_ValidCondition_StillEvaluates()
    {
        // Arrange
        var condition = CreateCondition(op: ConditionOperator.GreaterThan, expectedValue: "30");

        // Act
        var result = condition.Evaluate("45");

        // Assert
        result.Should().BeTrue();
    }
}
