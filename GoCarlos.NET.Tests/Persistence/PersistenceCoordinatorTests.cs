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
using GoCarlos.NET.Persistence;
using GoCarlos.NET.Services.Impl;

namespace GoCarlos.NET.Tests.Persistence;

public class PersistenceCoordinatorTests
{
    [Fact]
    public async Task CancelledCloseResetsState()
    {
        PersistenceCoordinator coordinator = new();

        bool approved = await coordinator.RequestCloseAsync(() => false);

        Assert.False(approved);
        Assert.False(coordinator.CloseApproved);
        Assert.False(coordinator.CloseInProcess);
    }

    [Fact]
    public async Task ApprovedCloseSetsApprovedStateWithoutSecondConfirmation()
    {
        PersistenceCoordinator coordinator = new();
        int confirmationCount = 0;

        bool first = await coordinator.RequestCloseAsync(() => ++confirmationCount > 0);
        bool second = await coordinator.RequestCloseAsync(() => ++confirmationCount > 0);

        Assert.True(first);
        Assert.True(second);
        Assert.True(coordinator.CloseApproved);
        Assert.Equal(1, confirmationCount);
    }

    [Fact]
    public async Task DuplicateCloseWhileInProcessDoesNotStartAnotherRequest()
    {
        PersistenceCoordinator coordinator = new();
        Assert.True(coordinator.TryBeginOperation(out GoCarlosOperation? operation));
        int confirmationCount = 0;

        // The first request waits for the running operation before confirming.
        Task<bool> first = coordinator.RequestCloseAsync(() => ++confirmationCount > 0);
        Task<bool> duplicate = coordinator.RequestCloseAsync(() => ++confirmationCount > 0);

        Assert.True(coordinator.CloseInProcess);
        Assert.False(await duplicate);
        Assert.Equal(0, confirmationCount);

        operation.Dispose();
        Assert.True(await first);
        Assert.Equal(1, confirmationCount);
        Assert.True(coordinator.CloseApproved);
        Assert.False(coordinator.CloseInProcess);
    }

    [Fact]
    public async Task FailedCloseCheckResetsState()
    {
        PersistenceCoordinator coordinator = new();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            coordinator.RequestCloseAsync(() => throw new InvalidOperationException("Close check failed")));

        Assert.False(coordinator.CloseApproved);
        Assert.False(coordinator.CloseInProcess);
        Assert.True(coordinator.TryBeginOperation(out GoCarlosOperation? operation));
        operation.Dispose();
    }

    [Fact]
    public async Task IdleCloseCompletesImmediatelyAndRequiresOneConfirmation()
    {
        PersistenceCoordinator coordinator = new();
        int confirmationCount = 0;

        Task<bool> closeRequest = coordinator.RequestCloseAsync(() => ++confirmationCount > 0);

        Assert.True(closeRequest.IsCompleted);
        Assert.True(await closeRequest);
        Assert.Equal(1, confirmationCount);
    }

    [Fact]
    public async Task ApprovedClose_BlocksOperationsAndReplacement_UntilReset()
    {
        PersistenceCoordinator coordinator = new();
        TournamentState state = new(new Tournament(5));
        Assert.True(await coordinator.RequestCloseAsync(() => true));

        Assert.False(coordinator.TryBeginOperation(out _));
        Assert.False(coordinator.TryReplace(state, new Tournament(5)));
        Assert.False(coordinator.TryApplyLoaded(state, new Tournament(5), state.Tournament));

        coordinator.ResetClose();

        Assert.False(coordinator.CloseApproved);
        Assert.True(coordinator.TryReplace(state, new Tournament(5)));
        Assert.True(coordinator.TryApplyLoaded(state, new Tournament(5), state.Tournament));
        Assert.True(coordinator.TryBeginOperation(out GoCarlosOperation? operation));
        operation.Dispose();
    }

    [Fact]
    public async Task RejectedClose_DoesNotBlockOperations()
    {
        PersistenceCoordinator coordinator = new();

        Assert.False(await coordinator.RequestCloseAsync(() => false));

        Assert.True(coordinator.TryBeginOperation(out GoCarlosOperation? operation));
        operation.Dispose();
    }

    [Fact]
    public async Task CloseConfirmation_RunsWhileBarrierBlocksNewOperations()
    {
        PersistenceCoordinator coordinator = new();
        bool operationStartedDuringConfirm = true;

        await coordinator.RequestCloseAsync(() =>
        {
            operationStartedDuringConfirm = coordinator.TryBeginOperation(out _);
            return false;
        });

        Assert.False(operationStartedDuringConfirm);
    }

    [Fact]
    public void OnlyOneOperationRunsAtATime()
    {
        PersistenceCoordinator coordinator = new();

        Assert.True(coordinator.TryBeginOperation(out GoCarlosOperation? first));
        Assert.True(coordinator.IsOperationActive);
        Assert.False(coordinator.TryBeginOperation(out _));

        first.Dispose();

        Assert.False(coordinator.IsOperationActive);
        Assert.True(coordinator.TryBeginOperation(out GoCarlosOperation? second));
        second.Dispose();
    }

    [Fact]
    public void Barrier_BlocksOperationsUntilAllBarriersAreDisposed()
    {
        PersistenceCoordinator coordinator = new();
        GoCarlosBarrier first = coordinator.AcquireBarrier();
        GoCarlosBarrier second = coordinator.AcquireBarrier();

        Assert.True(first.ActivePersistence.IsCompletedSuccessfully);
        Assert.False(coordinator.TryBeginOperation(out _));

        first.Dispose();
        first.Dispose(); // double dispose must not release the other barrier
        Assert.False(coordinator.TryBeginOperation(out _));

        second.Dispose();
        Assert.True(coordinator.TryBeginOperation(out GoCarlosOperation? operation));
        operation.Dispose();
    }

    [Fact]
    public void TryApplyLoaded_IsRejectedWhileBarrierHeld_TryReplaceIsNot()
    {
        PersistenceCoordinator coordinator = new();
        Tournament original = new(5);
        TournamentState state = new(original);
        Tournament loaded = new(5);
        Tournament created = new(5);

        using (coordinator.AcquireBarrier())
        {
            Assert.False(coordinator.TryApplyLoaded(state, loaded, original));
            Assert.Same(original, state.Tournament);

            Assert.True(coordinator.TryReplace(state, created));
            Assert.Same(created, state.Tournament);
        }

        // The load was overtaken by the replacement, so it is not applied even without a barrier.
        Assert.False(coordinator.TryApplyLoaded(state, loaded, original));
        Assert.True(coordinator.TryApplyLoaded(state, loaded, created));
        Assert.Same(loaded, state.Tournament);
    }

    [Fact]
    public void Replacements_RaiseOneEventOnlyWhenApplied()
    {
        PersistenceCoordinator coordinator = new();
        Tournament original = new(5);
        TournamentState state = new(original);
        List<Tournament> received = [];
        state.TournamentStateChanged += (_, e) => received.Add(e.Tournament);
        Tournament created = new(5);
        Tournament loaded = new(5);

        Assert.True(coordinator.TryReplace(state, created));
        Assert.False(coordinator.TryReplace(state, created));           // already current
        Assert.False(coordinator.TryApplyLoaded(state, loaded, original)); // overtaken
        Assert.True(coordinator.TryApplyLoaded(state, loaded, created));

        Assert.Equal([created, loaded], received);
    }

    [Fact]
    public void Replacements_NotifyAfterReleasingTheCoordinatorLock()
    {
        PersistenceCoordinator coordinator = new();
        TournamentState state = new(new Tournament(5));
        List<bool> lockFreeDuringHandler = [];

        // The lock is re-entrant, so the check must run on another thread to detect a held lock.
        state.TournamentStateChanged += (_, _) =>
            lockFreeDuringHandler.Add(Task.Run(() => coordinator.CloseApproved).Wait(TimeSpan.FromSeconds(5)));

        Assert.True(coordinator.TryReplace(state, new Tournament(5)));
        Assert.True(coordinator.TryApplyLoaded(state, new Tournament(5), state.Tournament));

        Assert.Equal([true, true], lockFreeDuringHandler);
    }

    [Fact]
    public void Replacements_HandlerExceptionPropagatesAfterTheSwap()
    {
        PersistenceCoordinator coordinator = new();
        TournamentState state = new(new Tournament(5));
        state.TournamentStateChanged += (_, _) => throw new InvalidOperationException("refresh failed");
        Tournament created = new(5);

        Assert.Throws<InvalidOperationException>(() => coordinator.TryReplace(state, created));

        Assert.Same(created, state.Tournament);
    }

    [Fact]
    public async Task Barrier_ActivePersistence_CompletesWhenOperationEnds()
    {
        PersistenceCoordinator coordinator = new();
        Assert.True(coordinator.TryBeginOperation(out GoCarlosOperation? operation));

        using GoCarlosBarrier barrier = coordinator.AcquireBarrier();
        Assert.False(barrier.ActivePersistence.IsCompleted);

        operation.Dispose();
        await barrier.ActivePersistence;

        Assert.True(barrier.ActivePersistence.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task CancelActiveOperation_CancelsToken_ButWaitersWaitForWorkToEnd()
    {
        PersistenceCoordinator coordinator = new();
        Assert.True(coordinator.TryBeginOperation(out GoCarlosOperation? operation));
        CancellationToken token = operation.Token;
        using GoCarlosBarrier barrier = coordinator.AcquireBarrier();

        coordinator.CancelActiveOperation();

        Assert.True(token.IsCancellationRequested);
        Assert.False(barrier.ActivePersistence.IsCompleted);
        Assert.True(coordinator.IsOperationActive);

        operation.Dispose();
        await barrier.ActivePersistence;
        Assert.True(barrier.ActivePersistence.IsCompletedSuccessfully);
    }

    [Fact]
    public void CancelActiveOperation_WhenIdleOrAfterEnd_DoesNothing()
    {
        PersistenceCoordinator coordinator = new();
        coordinator.CancelActiveOperation();

        Assert.True(coordinator.TryBeginOperation(out GoCarlosOperation? operation));
        operation.Dispose();
        operation.Dispose();

        coordinator.CancelActiveOperation();
        Assert.False(coordinator.IsOperationActive);
    }

    [Fact]
    public void ResetClose_DoesNotCancelActiveOperationOrReleaseBarriers()
    {
        PersistenceCoordinator coordinator = new();
        Assert.True(coordinator.TryBeginOperation(out GoCarlosOperation? operation));

        coordinator.ResetClose();

        Assert.False(operation.Token.IsCancellationRequested);
        Assert.True(coordinator.IsOperationActive);
        operation.Dispose();

        using (coordinator.AcquireBarrier())
        {
            coordinator.ResetClose();
            Assert.False(coordinator.TryBeginOperation(out _));
        }
    }
}
