#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using FeatureFlags.Models;

namespace FeatureFlags.Services;

/// <summary>
/// Non-blocking sink for audit entries. Writes are queued and persisted in the background.
/// </summary>
public interface IAuditLogger
{
    /// <summary>
    /// Queues an audit entry for background persistence. Completes once the entry is queued,
    /// not once it is stored.
    /// </summary>
    /// <param name="entry">The audit entry to persist.</param>
    /// <param name="cancellationToken">Cancels waiting for queue space (only relevant when the queue is full).</param>
    /// <exception cref="InvalidOperationException">Thrown when the logger is shutting down and no longer accepts entries.</exception>
    ValueTask LogAsync(AuditLog entry, CancellationToken cancellationToken = default);

    /// <summary>
    /// Waits until every entry queued before this call has been processed by the background writer.
    /// </summary>
    /// <param name="cancellationToken">Cancels the wait; queued entries are still processed.</param>
    Task FlushAsync(CancellationToken cancellationToken = default);
}
