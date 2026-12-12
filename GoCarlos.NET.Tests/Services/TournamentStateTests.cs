// Copyright (C) 2023 Boris Dovčík
// This file is part of GoCarlos.NET.
//
// GoCarlos.NET is free software: you can redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the
// Free Software Foundation, either version 3, or (at your option) any
// later version.
//
// GoCarlos.NET is distributed in the hope that it will be useful, but
// WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License along
// with GoCarlos.NET. If not, see <https://www.gnu.org/licenses/>.

using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Services.Impl;

namespace GoCarlos.NET.Tests.Services;

public class TournamentStateTests
{
    [Fact]
    public void ReplaceEvents_CarryTheTournamentThatWasSet()
    {
        Tournament first = new(5);
        Tournament second = new(5);
        Tournament third = new(5);
        TournamentState state = new(first);
        List<Tournament> received = [];
        state.TournamentStateChanged += (_, e) => received.Add(e.Tournament);

        state.Replace(second);
        Assert.True(state.TrySwap(third, expected: second));
        Assert.Equal([second], received); // TrySwap itself raises nothing.
        state.NotifyReplaced(third);
        Assert.False(state.TrySwap(second, expected: first));

        Assert.Equal([second, third], received);
        Assert.Same(third, state.Tournament);
    }

    [Fact]
    public void ReplacingWithSameTournament_ReportsNoChangeAndRaisesNoEvent()
    {
        Tournament first = new(5);
        TournamentState state = new(first);
        int events = 0;
        state.TournamentStateChanged += (_, _) => events++;

        state.Replace(first);

        Assert.False(state.TrySwap(first));
        Assert.False(state.TrySwap(first, expected: first));
        Assert.Equal(0, events);
    }

    [Fact]
    public void TrySwap_RejectsNullReplacement()
    {
        TournamentState state = new(new Tournament(5));

        Assert.Throws<ArgumentNullException>(() => state.TrySwap(null!));
        Assert.Throws<ArgumentNullException>(() => state.Replace(null!));
    }

    [Fact]
    public void NotifyChanged_ReportsCurrentTournamentAndSkipsNone()
    {
        Tournament first = new(5);
        TournamentState state = new(first);
        List<(Tournament Tournament, TournamentChangeType Changes)> received = [];
        state.TournamentStateChanged += (_, e) => received.Add((e.Tournament, e.Changes));

        state.NotifyChanged(TournamentChangeType.None);
        state.NotifyChanged(TournamentChangeType.PlayersChanged);

        (Tournament tournament, TournamentChangeType changes) = Assert.Single(received);
        Assert.Same(first, tournament);
        Assert.Equal(TournamentChangeType.PlayersChanged, changes);
    }

    [Fact]
    public void StaleReplaceNotification_IsDropped()
    {
        Tournament first = new(5);
        Tournament second = new(5);
        Tournament third = new(5);
        TournamentState state = new(first);
        List<Tournament> received = [];
        state.TournamentStateChanged += (_, e) => received.Add(e.Tournament);

        Assert.True(state.TrySwap(second));
        Assert.True(state.TrySwap(third));

        // Notifications arrive in the wrong order: the newer one first.
        state.NotifyReplaced(third);
        state.NotifyReplaced(second);

        Assert.Same(third, Assert.Single(received));
        Assert.Same(third, state.Tournament);
    }

    [Fact]
    public async Task ConcurrentReplacements_AreDeliveredOneAtATimeInOrder()
    {
        Tournament first = new(5);
        Tournament second = new(5);
        Tournament third = new(5);
        TournamentState state = new(first);
        List<Tournament> received = [];
        int handlersRunning = 0;
        int maxHandlersRunning = 0;
        TaskCompletionSource secondHandlerEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim releaseSecondHandler = new(false);

        state.TournamentStateChanged += (_, e) =>
        {
            int running = Interlocked.Increment(ref handlersRunning);
            InterlockedMax(ref maxHandlersRunning, running);

            lock (received)
                received.Add(e.Tournament);

            if (ReferenceEquals(e.Tournament, second))
            {
                secondHandlerEntered.TrySetResult();
                releaseSecondHandler.Wait(TimeSpan.FromSeconds(5));
            }

            Interlocked.Decrement(ref handlersRunning);
        };

        Task replaceSecond = Task.Run(() => state.Replace(second));
        await secondHandlerEntered.Task;

        Task replaceThird = Task.Run(() => state.Replace(third));

        // Deterministic precondition: the third tournament is already swapped in,
        // so its notification is pending while the second's handler is still running.
        Assert.True(SpinWait.SpinUntil(() => ReferenceEquals(state.Tournament, third), TimeSpan.FromSeconds(5)));
        using var cts = new CancellationTokenSource();
        Task finished = await Task.WhenAny(replaceThird, Task.Delay(TimeSpan.FromMilliseconds(50), cts.Token));
        cts.Cancel();
        Assert.NotSame(replaceThird, finished);

        releaseSecondHandler.Set();
        await Task.WhenAll(replaceSecond, replaceThird);

        Assert.Equal(1, maxHandlersRunning);
        Assert.Equal([second, third], received);
        Assert.Same(third, state.Tournament);
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int current = Volatile.Read(ref target);
        while (value > current)
        {
            int previous = Interlocked.CompareExchange(ref target, value, current);
            if (previous == current) return;
            current = previous;
        }
    }
}
