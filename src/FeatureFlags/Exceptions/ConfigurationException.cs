#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace FeatureFlags.Exceptions;

/// <summary>
/// Thrown when there's an issue with application configuration.
/// </summary>
public class ConfigurationException : FeatureFlagException
{
    /// <summary>
    /// Gets the name of the configuration key or setting that failed validation, if applicable.
    /// </summary>
    public string? FailedField { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigurationException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The message that describes the error. An empty string is stored as-is and reported by <c>Validate</c>.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public ConfigurationException(string message) : base(message, "CONFIG_ERROR")
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigurationException"/> class with a specified error message and the name of the configuration key that failed.
    /// </summary>
    /// <param name="message">The message that describes the error. An empty string is stored as-is and reported by <c>Validate</c>.</param>
    /// <param name="failedField">The name of the configuration key or setting that failed validation.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public ConfigurationException(string message, string failedField) : base(message, "CONFIG_ERROR")
    {
        ArgumentNullException.ThrowIfNull(message);
        FailedField = failedField;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigurationException"/> class with a specified error message and a reference to the inner exception that is the cause of this exception.
    /// </summary>
    /// <param name="message">The message that describes the error. An empty string is stored as-is and reported by <c>Validate</c>.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> or <paramref name="innerException"/> is <c>null</c>.</exception>
    public ConfigurationException(string message, Exception innerException) : base(message, "CONFIG_ERROR", innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigurationException"/> class with a specified error message, the name of the configuration key that failed, and a reference to the inner exception.
    /// </summary>
    /// <param name="message">The message that describes the error. An empty string is stored as-is and reported by <c>Validate</c>.</param>
    /// <param name="failedField">The name of the configuration key or setting that failed validation.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/>, <paramref name="failedField"/>, or <paramref name="innerException"/> is <c>null</c>.</exception>
    public ConfigurationException(string message, string failedField, Exception innerException) : base(message, "CONFIG_ERROR", innerException)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(failedField);
        ArgumentNullException.ThrowIfNull(innerException);
        FailedField = failedField;
    }
}

/// <summary>
/// Thrown when database configuration is invalid or missing.
/// </summary>
public class DatabaseConfigurationException : ConfigurationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseConfigurationException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public DatabaseConfigurationException(string message) : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseConfigurationException"/> class with a specified error message and the name of the configuration key that failed.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="failedField">The name of the configuration key or setting that failed validation.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> or <paramref name="failedField"/> is <c>null</c>.</exception>
    public DatabaseConfigurationException(string message, string failedField) : base(message, failedField)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseConfigurationException"/> class with a specified error message and a reference to the inner exception.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> or <paramref name="innerException"/> is <c>null</c>.</exception>
    public DatabaseConfigurationException(string message, Exception innerException) : base(message, innerException)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseConfigurationException"/> class with a specified error message, the name of the configuration key that failed, and a reference to the inner exception.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="failedField">The name of the configuration key or setting that failed validation.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/>, <paramref name="failedField"/>, or <paramref name="innerException"/> is <c>null</c>.</exception>
    public DatabaseConfigurationException(string message, string failedField, Exception innerException) : base(message, failedField, innerException)
    {
    }
}

/// <summary>
/// Thrown when HTTP client configuration is invalid.
/// </summary>
public class HttpClientConfigurationException : ConfigurationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="HttpClientConfigurationException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public HttpClientConfigurationException(string message) : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="HttpClientConfigurationException"/> class with a specified error message and the name of the configuration key that failed.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="failedField">The name of the configuration key or setting that failed validation.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> or <paramref name="failedField"/> is <c>null</c>.</exception>
    public HttpClientConfigurationException(string message, string failedField) : base(message, failedField)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="HttpClientConfigurationException"/> class with a specified error message and a reference to the inner exception.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> or <paramref name="innerException"/> is <c>null</c>.</exception>
    public HttpClientConfigurationException(string message, Exception innerException) : base(message, innerException)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="HttpClientConfigurationException"/> class with a specified error message, the name of the configuration key that failed, and a reference to the inner exception.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="failedField">The name of the configuration key or setting that failed validation.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/>, <paramref name="failedField"/>, or <paramref name="innerException"/> is <c>null</c>.</exception>
    public HttpClientConfigurationException(string message, string failedField, Exception innerException) : base(message, failedField, innerException)
    {
    }
}
