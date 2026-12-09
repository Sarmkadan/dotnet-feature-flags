#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace FeatureFlags.Exceptions;

/// <summary>
/// Base exception for all feature flag related errors.
/// </summary>
public class FeatureFlagException : Exception {
    public string? ErrorCode { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="FeatureFlagException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The error message that explains the reason for the exception. An empty string is stored as-is.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public FeatureFlagException(string message) : base(message)
    {
        ArgumentNullException.ThrowIfNull(message);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FeatureFlagException"/> class with a specified error message and error code.
    /// </summary>
    /// <param name="message">The error message that explains the reason for the exception. An empty string is stored as-is.</param>
    /// <param name="errorCode">The error code associated with the exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> or <paramref name="errorCode"/> is <c>null</c>.</exception>
    public FeatureFlagException(string message, string errorCode) : base(message)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(errorCode);
        ErrorCode = errorCode;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FeatureFlagException"/> class with a specified error message and a reference to the inner exception that is the cause of this exception.
    /// </summary>
    /// <param name="message">The error message that explains the reason for the exception. An empty string is stored as-is.</param>
    /// <param name="innerException">The exception that is the cause of the current exception, or <c>null</c> if no inner exception is specified.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public FeatureFlagException(string message, Exception innerException)
        : base(message, innerException)
    {
        ArgumentNullException.ThrowIfNull(message);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FeatureFlagException"/> class with a specified error message, error code, and a reference to the inner exception that is the cause of this exception.
    /// </summary>
    /// <param name="message">The error message that explains the reason for the exception. An empty string is stored as-is.</param>
    /// <param name="errorCode">The error code associated with the exception.</param>
    /// <param name="innerException">The exception that is the cause of the current exception, or <c>null</c> if no inner exception is specified.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> or <paramref name="errorCode"/> is <c>null</c>.</exception>
    public FeatureFlagException(string message, string errorCode, Exception innerException)
        : base(message, innerException)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(errorCode);
        ErrorCode = errorCode;
    }
}

/// <summary>
/// Thrown when a feature flag is not found.
/// </summary>
public class FeatureFlagNotFoundException : FeatureFlagException {
    /// <summary>
    /// Initializes a new instance of the <see cref="FeatureFlagNotFoundException"/> class for the specified feature flag key.
    /// The message is generated from the key; the key itself is not validated for content.
    /// </summary>
    /// <param name="featureFlagKey">The key of the feature flag that was not found.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="featureFlagKey"/> is <c>null</c>.</exception>
    public FeatureFlagNotFoundException(string featureFlagKey)
        : base($"Feature flag '{featureFlagKey}' not found.", "FF_NOT_FOUND")
    {
        ArgumentNullException.ThrowIfNull(featureFlagKey);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FeatureFlagNotFoundException"/> class for the specified feature flag key and a reference to the inner exception that is the cause of this exception.
    /// </summary>
    /// <param name="featureFlagKey">The key of the feature flag that was not found.</param>
    /// <param name="innerException">The exception that is the cause of the current exception, or <c>null</c> if no inner exception is specified.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="featureFlagKey"/> is <c>null</c>.</exception>
    public FeatureFlagNotFoundException(string featureFlagKey, Exception innerException)
        : base($"Feature flag '{featureFlagKey}' not found.", "FF_NOT_FOUND", innerException)
    {
        ArgumentNullException.ThrowIfNull(featureFlagKey);
    }
}

/// <summary>
/// Thrown when a feature flag configuration is invalid.
/// </summary>
public class InvalidFeatureFlagException : FeatureFlagException {
    /// <summary>
    /// Initializes a new instance of the <see cref="InvalidFeatureFlagException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The error message that explains the reason for the exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public InvalidFeatureFlagException(string message)
        : base(message, "FF_INVALID_CONFIG")
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="InvalidFeatureFlagException"/> class with a specified error message and a reference to the inner exception.
    /// </summary>
    /// <param name="message">The error message that explains the reason for the exception.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public InvalidFeatureFlagException(string message, Exception innerException) : base(message, "FF_INVALID_CONFIG", innerException)
    {
    }
}

/// <summary>
/// Thrown when rule evaluation fails.
/// </summary>
public class RuleEvaluationException : FeatureFlagException {
    /// <summary>
    /// Initializes a new instance of the <see cref="RuleEvaluationException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The error message that explains the reason for the exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public RuleEvaluationException(string message)
        : base(message, "RULE_EVAL_ERROR")
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RuleEvaluationException"/> class with a specified error message and a reference to the inner exception.
    /// </summary>
    /// <param name="message">The error message that explains the reason for the exception.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public RuleEvaluationException(string message, Exception innerException)
        : base(message, "RULE_EVAL_ERROR", innerException)
    {
    }
}

/// <summary>
/// Thrown when database operation fails.
/// </summary>
public class FeatureFlagDataException : FeatureFlagException {
    /// <summary>
    /// Initializes a new instance of the <see cref="FeatureFlagDataException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The error message that explains the reason for the exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public FeatureFlagDataException(string message)
        : base(message, "DATA_ERROR")
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FeatureFlagDataException"/> class with a specified error message and a reference to the inner exception.
    /// </summary>
    /// <param name="message">The error message that explains the reason for the exception.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public FeatureFlagDataException(string message, Exception innerException)
        : base(message, "DATA_ERROR", innerException)
    {
    }
}
