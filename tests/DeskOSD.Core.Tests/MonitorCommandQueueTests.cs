using DeskOSD.Core.Services;

namespace DeskOSD.Core.Tests;

public sealed class MonitorCommandQueueTests
{
    [Fact]
    public async Task EnqueueAsync_ExecutesOperationsStrictlySequentially()
    {
        await using var queue = new MonitorCommandQueue(TimeSpan.Zero, maxRetries: 0);
        var active = 0;
        var maxConcurrency = 0;

        var tasks = Enumerable.Range(0, 5).Select(_ =>
            queue.EnqueueAsync(_ =>
            {
                var current = Interlocked.Increment(ref active);
                int prev;
                do
                {
                    prev = maxConcurrency;
                }
                while (current > prev && Interlocked.CompareExchange(ref maxConcurrency, current, prev) != prev);

                Thread.Sleep(15);
                Interlocked.Decrement(ref active);
                return true;
            })).ToArray();

        await Task.WhenAll(tasks);

        Assert.Equal(1, maxConcurrency);
    }

    [Fact]
    public async Task EnqueueAsync_RetriesOnTransientFailureAndReturnsSuccess()
    {
        await using var queue = new MonitorCommandQueue(TimeSpan.Zero, maxRetries: 2, retryDelay: TimeSpan.Zero);
        var attempts = 0;

        var result = await queue.EnqueueAsync(
            _ =>
            {
                attempts++;
                return attempts >= 3;
            },
            isTransientFailure: r => !r);

        Assert.True(result);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task EnqueueCoalescedWriteAsync_RapidBurst_CoalescesIntermediateValuesAndWritesFinalValue()
    {
        await using var queue = new MonitorCommandQueue(TimeSpan.Zero, maxRetries: 0);
        var gate = new ManualResetEventSlim(false);
        var writtenValues = new List<ushort>();

        var blocker = queue.EnqueueAsync(_ =>
        {
            gate.Wait(TimeSpan.FromSeconds(5));
            return true;
        });

        // Give the consumer a moment to pick up the blocker
        await Task.Delay(25);

        var t1 = queue.EnqueueCoalescedWriteAsync(0x10, 10, v => { writtenValues.Add(v); return true; });
        var t2 = queue.EnqueueCoalescedWriteAsync(0x10, 20, v => { writtenValues.Add(v); return true; });
        var t3 = queue.EnqueueCoalescedWriteAsync(0x10, 30, v => { writtenValues.Add(v); return true; });
        var t4 = queue.EnqueueCoalescedWriteAsync(0x10, 40, v => { writtenValues.Add(v); return true; });
        var t5 = queue.EnqueueCoalescedWriteAsync(0x10, 75, v => { writtenValues.Add(v); return true; });

        gate.Set();
        var results = await Task.WhenAll(t1, t2, t3, t4, t5);
        await blocker;

        Assert.All(results, Assert.True);
        Assert.NotEmpty(writtenValues);
        Assert.Equal((ushort)75, writtenValues[^1]);
        Assert.True(writtenValues.Count < 5, $"Expected coalesced writes (< 5), got {writtenValues.Count}");
    }

    [Fact]
    public async Task DisposeAsync_CancelsPendingWorkWithoutDeadlock()
    {
        var queue = new MonitorCommandQueue(TimeSpan.Zero, maxRetries: 0);
        var gate = new ManualResetEventSlim(false);

        var running = queue.EnqueueAsync(_ =>
        {
            gate.Wait(TimeSpan.FromSeconds(2));
            return true;
        });

        await Task.Delay(25);

        var pending = queue.EnqueueAsync(_ => true);
        var disposeTask = queue.DisposeAsync().AsTask();
        await Task.Delay(20);
        gate.Set();

        await disposeTask;
        await running;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }
}
