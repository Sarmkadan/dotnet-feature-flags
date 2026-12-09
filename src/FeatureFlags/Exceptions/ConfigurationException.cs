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
    /// Initializes a new instance of the <see cref="ConfigurationException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The message that describes the error. An empty string is stored as-is and reported by <c>Validate</c>.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public ConfigurationException(string message) : base(message, "CONFIG_ERROR")
    {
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
    /// Initializes a new instance of the <see cref="DatabaseConfigurationException"/> class with a specified error message and a reference to the inner exception.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> or <paramref name="innerException"/> is <c>null</c>.</exception>
    public DatabaseConfigurationException(string message, Exception innerException) : base(message, innerException)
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
    /// Initializes a new instance of the <see cref="HttpClientConfigurationException"/> class with a specified error message and a reference to the inner exception.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> or <paramref name="innerException"/> is <c>null</c>.</exception>
    public HttpClientConfigurationException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
