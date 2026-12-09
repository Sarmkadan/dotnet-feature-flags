#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Threading.Channels;
using FeatureFlags.Models;
using FeatureFlags.Repository;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FeatureFlags.Services;

/// <summary>
/// Non-blocking audit writer. Callers enqueue entries into a bounded channel; a background
/// writer persists them, one DI scope per entry so a failed write cannot poison later ones.
/// On shutdown the queue is closed and drained before the hosted service stops.
/// </summary>
/// <remarks>
/// The queue is in-memory: entries accepted but not yet written are lost if the process is killed
/// without a graceful stop. When the queue is full, <see cref="LogAsync"/> waits for space rather than dropping entries.
/// </remarks>
public sealed class AuditLogger : BackgroundService, IAuditLogger
{
    /// <summary>Default number of queued entries before callers wait for space.</summary>
    public const int DefaultCapacity = 10_000;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AuditLogger> _logger;
    private readonly Channel<Message> _channel;

    /// <summary>A queued audit entry, or a flush marker that is completed once everything queued before it is written.</summary>
    private readonly record struct Message(AuditLog? Entry, TaskCompletionSource? Flush);

    /// <summary>
    /// Initializes a new instance of the <see cref="AuditLogger"/> class.
    /// </summary>
    /// <param name="scopeFactory">Creates a scope per write so the scoped repository is resolved correctly from this singleton.</param>
    /// <param name="logger">The logger used to record write failures and shutdown progress.</param>
    /// <param name="capacity">The maximum number of entries waiting to be written.</param>
    public AuditLogger(IServiceScopeFactory scopeFactory, ILogger<AuditLogger> logger, int capacity = DefaultCapacity)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);

        _scopeFactory = scopeFactory;
        _logger = logger;
        _channel = Channel.CreateBounded<Message>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        });
    }

    /// <inheritdoc />
    public async ValueTask LogAsync(AuditLog entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        try
        {
            await _channel.Writer.WriteAsync(new Message(entry, null), cancellationToken);
        }
        catch (ChannelClosedException ex)
        {
            throw new InvalidOperationException("Audit logger is shutting down and no longer accepts entries.", ex);
        }
    }

    /// <inheritdoc />
    public async Task FlushAsync(CancellationToken cancellationToken = default)
    {
        var marker = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        try
        {
            await _channel.Writer.WriteAsync(new Message(null, marker), cancellationToken);
        }
        catch (ChannelClosedException)
        {
            // Queue already closed: the reader finishes only after everything queued has been written.
            await _channel.Reader.Completion.WaitAsync(cancellationToken);
            return;
        }

        await marker.Task.WaitAsync(cancellationToken);
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Intentionally ignores stoppingToken: shutdown is signalled by completing the channel in StopAsync,
        // and this loop exits only after every queued entry has been written.
        var reader = _channel.Reader;

        while (await reader.WaitToReadAsync(CancellationToken.None))
        {
            while (reader.TryRead(out var message))
            {
                await WriteAsync(message);
            }
        }

        _logger.LogInformation("Audit logger drained its queue and stopped");
    }

    /// <inheritdoc />
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        // Refuse new entries, then let ExecuteAsync drain what is already queued.
        // base.StopAsync returns early if the host's shutdown timeout elapses first.
        _channel.Writer.TryComplete();
        _logger.LogInformation("Audit logger stopping: no new entries accepted, draining queue");

        await base.StopAsync(cancellationToken);
    }

    private async Task WriteAsync(Message message)
    {
        try
        {
            if (message.Entry is { } entry)
            {
                try
                {
                    await using var scope = _scopeFactory.CreateAsyncScope();
                    var repository = scope.ServiceProvider.GetRequiredService<IAuditLogRepository>();
                    await repository.AddAsync(entry);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to persist audit entry for feature flag {Id}", entry.FeatureFlagId);
                }
            }
        }
        finally
        {
            message.Flush?.TrySetResult();
        }
    }
}
