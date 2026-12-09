#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System;
using System.Globalization;
using FeatureFlags.Enums;

namespace FeatureFlags.Models;

/// <summary>
/// Guards that reject malformed <see cref="Condition"/> instances by throwing <see cref="ArgumentException"/>.
/// </summary>
public static class ConditionValidation
{
    /// <summary>
    /// Ensures the condition is well-formed and can be evaluated safely.
    /// </summary>
    /// <param name="condition">The condition to check.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="condition"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// Thrown if the attribute name is null, empty or whitespace, the operator is not supported,
    /// or a numeric operator (<see cref="ConditionOperator.GreaterThan"/>, <see cref="ConditionOperator.LessThan"/>)
    /// has an <see cref="Condition.ExpectedValue"/> that is not a finite number.
    /// </exception>
    public static void EnsureValid(this Condition condition)
    {
        ArgumentNullException.ThrowIfNull(condition);

        if (string.IsNullOrWhiteSpace(condition.AttributeName))
        {
            throw new ArgumentException("Condition AttributeName cannot be null, empty, or whitespace.");
        }

        if (!IsSupportedOperator(condition.Operator))
        {
            throw new ArgumentException(
                $"Unsupported condition operator '{(int)condition.Operator}'. Supported operators are: {string.Join(", ", Enum.GetNames<ConditionOperator>())}.");
        }

        if (RequiresNumericValue(condition.Operator) && !IsFiniteNumber(condition.ExpectedValue))
        {
            throw new ArgumentException(
                $"Operator {condition.Operator} requires a finite numeric ExpectedValue, but got '{condition.ExpectedValue}'.");
        }
    }

    private static bool IsSupportedOperator(ConditionOperator op)
    {
        return op switch
        {
            ConditionOperator.Equals => true,
            ConditionOperator.NotEquals => true,
            ConditionOperator.Contains => true,
            ConditionOperator.StartsWith => true,
            ConditionOperator.EndsWith => true,
            ConditionOperator.GreaterThan => true,
            ConditionOperator.LessThan => true,
            ConditionOperator.In => true,
            _ => false
        };
    }

    private static bool RequiresNumericValue(ConditionOperator op)
    {
        return op is ConditionOperator.GreaterThan or ConditionOperator.LessThan;
    }

    private static bool IsFiniteNumber(string? value)
    {
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            && double.IsFinite(number);
    }
}
