using FluentAssertions;
using YtDownloader.Services;

namespace YtDownloader.Tests;

/// <summary>
/// Tests for <see cref="ParallelQueueProcessor{TItem}"/>, the bounded-concurrency
/// scheduler behind Advanced Mode's parallel download queue (issue #15).
///
/// Pure scheduling tests: no network, no process spawning, no UI. Concurrency
/// and cancellation behaviour is pinned with deterministic handshakes
/// (rendezvous barriers, TCS signalling) rather than timing sleeps wherever
/// possible, so the suite is not flaky on a loaded CI box.
/// </summary>
public class ParallelQueueProcessorTests
{
    // ── Construction ──────────────────────────────────────────────────────────

    [Fact]
    public void Ctor_MaxConcurrencyOfZero_Throws()
    {
        var act = () => new ParallelQueueProcessor<int>(0);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Ctor_NegativeMaxConcurrency_Throws()
    {
        var act = () => new ParallelQueueProcessor<int>(-3);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Ctor_ValidMaxConcurrency_IsExposed()
    {
        new ParallelQueueProcessor<int>(3).MaxConcurrency.Should().Be(3);
    }

    // ── Argument validation ───────────────────────────────────────────────────

    [Fact]
    public async Task RunAsync_NullItems_Throws()
    {
        var processor = new ParallelQueueProcessor<int>(2);
        var act = () => processor.RunAsync(
            (IReadOnlyList<int>)null!,
            (item, ct) => Task.CompletedTask,
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task RunAsync_NullWorker_Throws()
    {
        var processor = new ParallelQueueProcessor<int>(2);
        var act = () => processor.RunAsync(
            new[] { 1 },
            null!,
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    // ── Basic scheduling ──────────────────────────────────────────────────────

    [Fact]
    public async Task RunAsync_EmptyItems_ReturnsEmptyWithoutInvokingWorker()
    {
        var called = 0;

        var result = await new ParallelQueueProcessor<int>(2).RunAsync(
            Array.Empty<int>(),
            (item, ct) => { Interlocked.Increment(ref called); return Task.CompletedTask; },
            CancellationToken.None);

        result.Should().BeEmpty();
        called.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_ProcessesEveryItemExactlyOnce_IndexAligned()
    {
        var items = Enumerable.Range(0, 5).ToList();
        var seen = new List<int>();

        var result = await new ParallelQueueProcessor<int>(2).RunAsync(
            items,
            (item, ct) => { lock (seen) seen.Add(item); return Task.CompletedTask; },
            CancellationToken.None);

        result.Should().HaveCount(5);
        result.Should().OnlyContain(d => d == QueueItemDisposition.Started);
        seen.Should().BeEquivalentTo(items);
    }

    // ── Concurrency bounds ────────────────────────────────────────────────────

    [Fact]
    public async Task RunAsync_NeverExceedsMaxConcurrency()
    {
        const int cap = 2;
        var current = 0;
        var maxObserved = 0;

        var result = await new ParallelQueueProcessor<int>(cap).RunAsync(
            Enumerable.Range(0, 8).ToList(),
            async (item, ct) =>
            {
                var now = Interlocked.Increment(ref current);
                int observed;
                while ((observed = Volatile.Read(ref maxObserved)) < now &&
                       Interlocked.CompareExchange(ref maxObserved, now, observed) != observed)
                {
                    // Another worker won the race to record; retry.
                }

                await Task.Delay(20, ct);
                Interlocked.Decrement(ref current);
            },
            CancellationToken.None);

        result.Should().OnlyContain(d => d == QueueItemDisposition.Started);
        maxObserved.Should().BeLessOrEqualTo(cap);
    }

    [Fact]
    public async Task RunAsync_LetsMaxConcurrencyItemsRunAtOnce()
    {
        // Deterministic proof the cap is not 1: the first `cap` workers
        // rendezvous on a barrier that only completes when all `cap` are in
        // flight. A scheduler that serializes could never satisfy the barrier,
        // so the run would fail on the wait timeout.
        const int cap = 3;
        var arrived = 0;
        var rendezvous = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var run = new ParallelQueueProcessor<int>(cap).RunAsync(
            Enumerable.Range(0, 6).ToList(),
            async (item, ct) =>
            {
                var n = Interlocked.Increment(ref arrived);
                if (n == cap) rendezvous.TrySetResult();
                if (n <= cap)
                {
                    await rendezvous.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
                }
            },
            CancellationToken.None);

        await run; // completes only because the rendezvous succeeded

        arrived.Should().Be(6);
    }

    [Fact]
    public async Task RunAsync_MaxConcurrencyOfOne_RunsStrictlySequentially()
    {
        // Mirror of the high-water test at cap=1: overlap is impossible by
        // construction, so the maximum must be exactly 1.
        var current = 0;
        var maxObserved = 0;

        var result = await new ParallelQueueProcessor<int>(1).RunAsync(
            Enumerable.Range(0, 4).ToList(),
            async (item, ct) =>
            {
                var now = Interlocked.Increment(ref current);
                int observed;
                while ((observed = Volatile.Read(ref maxObserved)) < now &&
                       Interlocked.CompareExchange(ref maxObserved, now, observed) != observed)
                {
                    // Retry.
                }

                await Task.Delay(10, ct);
                Interlocked.Decrement(ref current);
            },
            CancellationToken.None);

        result.Should().OnlyContain(d => d == QueueItemDisposition.Started);
        maxObserved.Should().Be(1);
    }

    // ── Cancellation ──────────────────────────────────────────────────────────

    [Fact]
    public async Task RunAsync_AlreadyCancelled_SkipsEverythingWithoutInvokingWorkers()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var called = 0;

        var result = await new ParallelQueueProcessor<int>(2).RunAsync(
            Enumerable.Range(0, 5).ToList(),
            (item, ct) => { Interlocked.Increment(ref called); return Task.CompletedTask; },
            cts.Token);

        result.Should().HaveCount(5);
        result.Should().OnlyContain(d => d == QueueItemDisposition.SkippedCancelled);
        called.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_CancelMidRun_InFlightWorkerSeesToken_QueuedItemsAreSkipped()
    {
        using var cts = new CancellationTokenSource();
        var items = Enumerable.Range(0, 4).ToList();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var inFlightObservedCancellation = false;

        var run = new ParallelQueueProcessor<int>(1).RunAsync(
            items,
            async (item, ct) =>
            {
                if (item != 0) return; // only item 0 does the long work

                started.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                }
                catch (OperationCanceledException)
                {
                    inFlightObservedCancellation = true;
                }
            },
            cts.Token);

        // Wait until item 0 is genuinely in flight, then press "Stop".
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cts.Cancel();

        var result = await run; // must complete without throwing

        result.Should().HaveCount(4);
        result[0].Should().Be(QueueItemDisposition.Started);
        result[1].Should().Be(QueueItemDisposition.SkippedCancelled);
        result[2].Should().Be(QueueItemDisposition.SkippedCancelled);
        result[3].Should().Be(QueueItemDisposition.SkippedCancelled);
        inFlightObservedCancellation.Should().BeTrue(
            "the in-flight worker receives the same shared token");
    }

    // ── Failure handling ──────────────────────────────────────────────────────

    [Fact]
    public async Task RunAsync_WorkerThrows_FailurePropagates_ButBatchCompletes()
    {
        var completed = new List<int>();

        var act = () => new ParallelQueueProcessor<int>(2).RunAsync(
            Enumerable.Range(0, 3).ToList(),
            (item, ct) =>
            {
                if (item == 1) throw new InvalidOperationException("boom");
                lock (completed) completed.Add(item);
                return Task.CompletedTask;
            },
            CancellationToken.None);

        // A single worker failure surfaces as that worker's exception itself.
        await act.Should().ThrowAsync<InvalidOperationException>();

        // The failing item must not strand the others: both survivors ran.
        completed.Should().BeEquivalentTo(new[] { 0, 2 });
    }

    // ── Out-of-order completion ───────────────────────────────────────────────

    [Fact]
    public async Task RunAsync_ItemsCompletingOutOfOrder_DispositionsStayIndexAligned()
    {
        // Item 0 finishes last; item 1 finishes first. Dispositions are
        // aligned with the input indices, never with completion order.
        var completionOrder = new List<string>();

        var result = await new ParallelQueueProcessor<string>(2).RunAsync(
            new[] { "slow", "fast" },
            async (item, ct) =>
            {
                await Task.Delay(item == "slow" ? 200 : 10, ct);
                lock (completionOrder) completionOrder.Add(item);
            },
            CancellationToken.None);

        result.Should().Equal(QueueItemDisposition.Started, QueueItemDisposition.Started);
        completionOrder.Should().Equal("fast", "slow");
    }
}
