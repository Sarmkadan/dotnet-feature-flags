#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace FeatureFlags.Exceptions;

/// <summary>
/// Thrown when input validation fails.
/// </summary>
public class ValidationException : FeatureFlagException
{
    public Dictionary<string, string> Errors { get; } = new();

    /// <summary>
    /// Gets the name of the first field that failed validation, if any errors are present.
    /// Returns the first key from the <see cref="Errors"/> dictionary, or <c>null</c> if no errors exist.
    /// </summary>
    public string? FailedField => Errors?.Keys.FirstOrDefault();

    /// <summary>
    /// Initializes a new instance of the <see cref="ValidationException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The message that describes the validation error.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public ValidationException(string message) : base(message, "VALIDATION_ERROR")
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ValidationException"/> class with a specified error message and a collection of field errors.
    /// </summary>
    /// <param name="message">The message that describes the validation error.</param>
    /// <param name="errors">A dictionary of field names to their corresponding validation error messages.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public ValidationException(string message, Dictionary<string, string> errors) : base(message, "VALIDATION_ERROR")
    {
        Errors = errors;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ValidationException"/> class with a specified error message and a reference to the inner exception that is the cause of this exception.
    /// </summary>
    /// <param name="message">The message that describes the validation error.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public ValidationException(string message, Exception innerException) : base(message, "VALIDATION_ERROR", innerException)
    {
    }
}

/// <summary>
/// Thrown when webhook validation fails.
/// </summary>
public class WebhookValidationException : ValidationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WebhookValidationException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The message that describes the validation error.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public WebhookValidationException(string message) : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="WebhookValidationException"/> class with a specified error message and a collection of field errors.
    /// </summary>
    /// <param name="message">The message that describes the validation error.</param>
    /// <param name="errors">A dictionary of field names to their corresponding validation error messages.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public WebhookValidationException(string message, Dictionary<string, string> errors) : base(message, errors)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="WebhookValidationException"/> class with a specified error message and a reference to the inner exception.
    /// </summary>
    /// <param name="message">The message that describes the validation error.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is <c>null</c>.</exception>
    public WebhookValidationException(string message, Exception innerException) : base(message, innerException)
    {
    }
}