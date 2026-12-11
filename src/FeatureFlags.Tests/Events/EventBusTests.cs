#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using FeatureFlags.Events;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FeatureFlags.Tests.Events;

/// <summary>
/// Dispatch behaviour of EventBus: interest filtering, error modes, retries, cancellation and
/// subscription changes during publish. Retry delays are set to 1 ms so the retry paths run quickly.
/// </summary>
public sealed class EventBusTests
{
    private const string UpdatedEvent = "FeatureFlagUpdated";

    [Fact]
    public async Task Publish_DeliversOnlyToSubscribersInterestedInTheEventType()
    {
        var bus = CreateBus();
        var matching = new RecordingSubscriber(UpdatedEvent);
        var wildcard = new RecordingSubscriber("*");
        var other = new RecordingSubscriber("FeatureFlagDeleted");
        bus.Subscribe(matching);
        bus.Subscribe(wildcard);
        bus.Subscribe(other);

        await Publish(bus);

        matching.Received.Should().ContainSingle().Which.EventType.Should().Be(UpdatedEvent);
        wildcard.Received.Should().ContainSingle();
        other.Received.Should().BeEmpty();
    }

    [Fact]
    public async Task Publish_DeliversOnceToSubscriberListingBothSpecificTypeAndWildcard()
    {
        var bus = CreateBus();
        var subscriber = new RecordingSubscriber(UpdatedEvent, "*");
        bus.Subscribe(subscriber);

        await Publish(bus);

        subscriber.Received.Should().ContainSingle();
    }

    [Fact]
    public async Task FailFast_PropagatesFirstSubscriberException_AndStillCallsLaterSubscribers()
    {
        var bus = CreateBus(EventBusErrorMode.FailFast);
        var first = new RecordingSubscriber(Fail("first"), "*");
        var second = new RecordingSubscriber(Fail("second"), "*");
        var third = new RecordingSubscriber("*");
        bus.Subscribe(first);
        bus.Subscribe(second);
        bus.Subscribe(third);

        var act = () => Publish(bus);

        // Task.WhenAll waits for every dispatch and reports faults in subscription order.
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("first");
        first.Received.Should().ContainSingle("FailFast never retries");
        second.Received.Should().ContainSingle();
        third.Received.Should().ContainSingle();
    }

    [Fact]
    public async Task Isolate_RetriesExactlyMaxRetryAttemptsAndReportsRetryNumbersToCallback()
    {
        var callbacks = new List<(IEventSubscriber Subscriber, FeatureFlagEvent Event, Exception Exception, int Attempt)>();
        var bus = CreateBus(EventBusErrorMode.Isolate, maxRetryAttempts: 3,
            (subscriber, @event, exception, attempt) => callbacks.Add((subscriber, @event, exception, attempt)));
        var failing = new RecordingSubscriber(Fail("boom"), "*");
        bus.Subscribe(failing);

        await Publish(bus);

        // One initial call plus MaxRetryAttempts retries.
        failing.Received.Should().HaveCount(4);

        // The callback fires once per failing subscriber, after retries are exhausted.
        // Its attempt value is the retry count (MaxRetryAttempts), not the call count.
        callbacks.Should().ContainSingle();
        var callback = callbacks.Single();
        callback.Subscriber.Should().BeSameAs(failing);
        callback.Event.EventType.Should().Be(UpdatedEvent);
        callback.Exception.Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("boom");
        callback.Attempt.Should().Be(3);
    }

    [Fact]
    public async Task Isolate_FailingSubscriberDoesNotStopOtherSubscribers()
    {
        var bus = CreateBus(EventBusErrorMode.Isolate, maxRetryAttempts: 2);
        var failing = new RecordingSubscriber(Fail("boom"), "*");
        var healthy = new RecordingSubscriber("*");
        bus.Subscribe(failing);
        bus.Subscribe(healthy);

        var act = () => Publish(bus);

        await act.Should().NotThrowAsync();
        failing.Received.Should().HaveCount(3);
        healthy.Received.Should().ContainSingle();
    }

    [Fact]
    public async Task Isolate_SubscriberSucceedingOnSecondRetry_StopsRetryingAndSkipsCallback()
    {
        var callbacks = new List<int>();
        var bus = CreateBus(EventBusErrorMode.Isolate, maxRetryAttempts: 5,
            (_, _, _, attempt) => callbacks.Add(attempt));
        // Calls 1 and 2 fail (initial call and retry 1); call 3 (retry 2) succeeds.
        var flaky = new RecordingSubscriber((call, _) =>
            call <= 2
                ? Task.FromException(new InvalidOperationException("transient"))
                : Task.CompletedTask, "*");
        bus.Subscribe(flaky);

        await Publish(bus);

        flaky.Received.Should().HaveCount(3);
        callbacks.Should().BeEmpty();
    }

    [Fact]
    public async Task Isolate_PreCancelledToken_StopsPublicationWithoutRetry()
    {
        var callbacks = new List<int>();
        var bus = CreateBus(EventBusErrorMode.Isolate, maxRetryAttempts: 3,
            (_, _, _, attempt) => callbacks.Add(attempt));
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var subscriber = new RecordingSubscriber((_, ct) =>
        {
            ct.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }, "*");
        bus.Subscribe(subscriber);

        var act = () => Publish(bus, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        subscriber.Received.Should().ContainSingle("cancellation must not trigger retries");
        callbacks.Should().BeEmpty();
    }

    [Fact]
    public async Task Isolate_TokenCancelledDuringFailingCall_StopsWithoutRetryDuringBackoff()
    {
        var callbacks = new List<int>();
        var bus = CreateBus(EventBusErrorMode.Isolate, maxRetryAttempts: 3,
            (_, _, _, attempt) => callbacks.Add(attempt));
        using var cts = new CancellationTokenSource();
        // The subscriber cancels the token and then throws a non-cancellation exception,
        // so the bus is in its retry backoff delay when it observes the cancellation.
        var subscriber = new RecordingSubscriber((_, _) =>
        {
            cts.Cancel();
            return Task.FromException(new InvalidOperationException("boom"));
        }, "*");
        bus.Subscribe(subscriber);

        var act = () => Publish(bus, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        subscriber.Received.Should().ContainSingle("cancelled backoff must not trigger another call");
        callbacks.Should().BeEmpty();
    }

    [Fact]
    public async Task Unsubscribe_DuringPublish_DoesNotThrow_AndTakesEffectOnNextPublish()
    {
        var bus = CreateBus();
        RecordingSubscriber? victim = null;
        var unsubscriber = new RecordingSubscriber((_, _) =>
        {
            bus.Unsubscribe(victim!);
            return Task.CompletedTask;
        }, "*");
        victim = new RecordingSubscriber("*");
        bus.Subscribe(unsubscriber);
        bus.Subscribe(victim);

        var act = () => Publish(bus);

        // Subscribers are snapshotted before dispatch, so the victim still receives this event.
        await act.Should().NotThrowAsync();
        victim.Received.Should().ContainSingle();

        await Publish(bus);

        victim.Received.Should().ContainSingle();
        unsubscriber.Received.Should().HaveCount(2);
    }

    [Fact]
    public async Task Subscribe_SameInstanceTwice_IsDeliveredOnceAndRemovedByOneUnsubscribe()
    {
        var bus = CreateBus();
        var subscriber = new RecordingSubscriber("*");
        bus.Subscribe(subscriber);
        bus.Subscribe(subscriber);

        await Publish(bus);
        subscriber.Received.Should().ContainSingle();

        bus.Unsubscribe(subscriber);
        await Publish(bus);
        subscriber.Received.Should().ContainSingle();
    }

    private static EventBus CreateBus(
        EventBusErrorMode errorMode = EventBusErrorMode.FailFast,
        int maxRetryAttempts = 3,
        SubscriberErrorCallback? errorCallback = null)
    {
        var options = new EventBusOptions
        {
            ErrorMode = errorMode,
            MaxRetryAttempts = maxRetryAttempts,
            BaseRetryDelayMs = 1
        };

        return new EventBus(NullLogger<EventBus>.Instance, options, errorCallback);
    }

    private static Task Publish(EventBus bus, CancellationToken cancellationToken = default)
        => bus.PublishAsync(UpdatedEvent, 1, "feature-flag", "tester", null, cancellationToken);

    private static Func<int, CancellationToken, Task> Fail(string message)
        => (_, _) => Task.FromException(new InvalidOperationException(message));

    /// <summary>
    /// Subscriber that records every delivered event. The behaviour delegate receives the 1-based
    /// call number (counting this delivery) and the token passed to HandleEventAsync.
    /// </summary>
    private sealed class RecordingSubscriber : IEventSubscriber
    {
        private readonly Func<int, CancellationToken, Task>? _behaviour;
        private readonly List<FeatureFlagEvent> _received = new();

        public RecordingSubscriber(params string[] interestedEventTypes)
        {
            InterestedEventTypes = interestedEventTypes;
        }

        public RecordingSubscriber(Func<int, CancellationToken, Task>? behaviour, params string[] interestedEventTypes)
        {
            _behaviour = behaviour;
            InterestedEventTypes = interestedEventTypes;
        }

        public string[] InterestedEventTypes { get; }

        public IReadOnlyList<FeatureFlagEvent> Received => _received;

        public Task HandleEventAsync(FeatureFlagEvent @event, CancellationToken cancellationToken = default)
        {
            _received.Add(@event);
            return _behaviour is null
                ? Task.CompletedTask
                : _behaviour(_received.Count, cancellationToken);
        }
    }
}
