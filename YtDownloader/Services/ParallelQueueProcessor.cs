using System.Runtime.ExceptionServices;

namespace YtDownloader.Services;

/// <summary>
/// Result of routing one queue item through <see cref="ParallelQueueProcessor{TItem}"/>.
/// </summary>
public enum QueueItemDisposition
{
    /// <summary>
    /// Cancellation was requested before the item acquired a concurrency slot,
    /// so its worker was never invoked.
    /// </summary>
    SkippedCancelled = 0,

    /// <summary>
    /// The worker was invoked for this item. The worker owns the item's final
    /// status (done / failed / cancelled); this value only records that the run
    /// reached it.
    /// </summary>
    Started = 1,
}

/// <summary>
/// Runs a batch of work items with bounded concurrency and a single shared
/// cancellation token. Used by the Advanced Mode download queue so several
/// yt-dlp processes can run at once while Stop still cancels everything in
/// flight (issue #15).
/// </summary>
/// <remarks>
/// The processor is pure scheduling: it never touches the UI, the network, or
/// processes, so the scheduling and cancellation semantics are unit-testable
/// in isolation. Each worker receives the same <paramref name="cancellationToken"/>,
/// so cancelling it (a) is observed by workers already in flight through that
/// token and (b) prevents items that have not started yet from being invoked —
/// those are reported as <see cref="QueueItemDisposition.SkippedCancelled"/>.
/// At most <see cref="MaxConcurrency"/> workers run at any moment.
/// </remarks>
public sealed class ParallelQueueProcessor<TItem>
{
    /// <summary>Maximum number of items processed concurrently.</summary>
    public int MaxConcurrency { get; }

    /// <summary>
    /// Creates a processor that runs at most <paramref name="maxConcurrency"/>
    /// items concurrently.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="maxConcurrency"/> is less than 1.
    /// </exception>
    public ParallelQueueProcessor(int maxConcurrency)
    {
        if (maxConcurrency < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxConcurrency), maxConcurrency,
                "Max concurrency must be at least 1.");
        }

        MaxConcurrency = maxConcurrency;
    }

    /// <summary>
    /// Runs <paramref name="processItem"/> for every item, with at most
    /// <see cref="MaxConcurrency"/> items in flight at once.
    /// </summary>
    /// <param name="items">The work items to process. May be empty.</param>
    /// <param name="processItem">
    /// The worker invoked once per item. It receives the shared cancellation
    /// token and should observe it (or let the underlying operation observe
    /// it) so in-flight work stops when cancellation is requested.
    /// </param>
    /// <param name="cancellationToken">
    /// The single shared token. Cancelling it stops items that have not yet
    /// started (they are skipped, not invoked) and is passed to every worker
    /// already in flight.
    /// </param>
    /// <returns>
    /// One disposition per input item, index-aligned with
    /// <paramref name="items"/>.
    /// </returns>
    /// <remarks>
    /// If a worker throws, the exception propagates from this method — but only
    /// after every item has been processed or skipped, so one failing item does
    /// not strand the rest of the batch. A single worker failure surfaces as
    /// that worker's exception itself; several failures surface as the
    /// <see cref="AggregateException"/> wrapping them. The download queue's
    /// worker catches its own exceptions, so this path is a safety net rather
    /// than normal flow.
    /// </remarks>
    public async Task<IReadOnlyList<QueueItemDisposition>> RunAsync(
        IReadOnlyList<TItem> items,
        Func<TItem, CancellationToken, Task> processItem,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(processItem);

        var dispositions = new QueueItemDisposition[items.Count];
        if (items.Count == 0)
        {
            return dispositions;
        }

        using var throttle = new SemaphoreSlim(MaxConcurrency);
        var tasks = new Task[items.Count];

        for (int i = 0; i < items.Count; i++)
        {
            int index = i;
            tasks[i] = RunOneAsync(items[index], index, dispositions,
                                   processItem, throttle, cancellationToken);
        }

        try
        {
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        catch (AggregateException aggregate)
            when (aggregate.InnerExceptions.Count == 1)
        {
            // Unwrap the single failure so callers see the worker's exception,
            // preserving its stack trace.
            ExceptionDispatchInfo.Capture(aggregate.InnerExceptions[0]).Throw();
            throw;
        }

        return dispositions;
    }

    private static async Task RunOneAsync(
        TItem item,
        int index,
        QueueItemDisposition[] dispositions,
        Func<TItem, CancellationToken, Task> processItem,
        SemaphoreSlim throttle,
        CancellationToken cancellationToken)
    {
        try
        {
            // Blocks until a concurrency slot is free. If cancellation is
            // requested while waiting (or before waiting), this throws
            // OperationCanceledException and the item is skipped without the
            // worker ever being invoked.
            await throttle.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            dispositions[index] = QueueItemDisposition.SkippedCancelled;
            return;
        }

        try
        {
            // Cancellation may have been requested between acquiring the slot
            // and reaching this point. Skip instead of invoking the worker, so
            // a Stop press never starts new downloads.
            if (cancellationToken.IsCancellationRequested)
            {
                dispositions[index] = QueueItemDisposition.SkippedCancelled;
                return;
            }

            dispositions[index] = QueueItemDisposition.Started;
            await processItem(item, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            throttle.Release();
        }
    }
}
