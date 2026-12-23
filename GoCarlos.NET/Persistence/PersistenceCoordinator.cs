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
using GoCarlos.NET.Services.Api;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;

namespace GoCarlos.NET.Persistence;

/// <summary>
/// Coordinates active persistence operations, close approval, tournament replacements, and
/// barriers that temporarily protect UI work from concurrent persistence changes.
/// </summary>
/// <remarks>
/// All mutable coordinator state is protected by the same lock. Callers that start an operation
/// must dispose the returned <see cref="GoCarlosOperation"/> when the operation ends.
/// </remarks>
internal sealed class PersistenceCoordinator
{
    private readonly Lock _lock = new();

    private GoCarlosOperation? _activeOperation;
    private int _barrierCount;
    private bool _closeApproved;
    private bool _closeInProcess;

    /// <summary>
    /// Gets whether the application has already been approved to close.
    /// </summary>
    public bool CloseApproved
    {
        get
        {
            lock (_lock)
            {
                return _closeApproved;
            }
        }
    }

    /// <summary>
    /// Gets whether a close request is currently waiting for persistence to finish or for the
    /// confirmation callback to complete.
    /// </summary>
    public bool CloseInProcess
    {
        get
        {
            lock (_lock)
            {
                return _closeInProcess;
            }
        }
    }

    /// <summary>
    /// Gets whether a load or save operation is currently active.
    /// </summary>
    public bool IsOperationActive
    {
        get
        {
            lock (_lock)
            {
                return _activeOperation is not null;
            }
        }
    }

    /// <summary>
    /// Starts a load or save operation.
    /// </summary>
    /// <param name="operation">
    /// When successful, receives the new operation that owns the active cancellation token.
    /// Otherwise, receives <see langword="null"/>.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if the operation started; otherwise <see langword="false"/> when
    /// another operation is running, a barrier is held, or closing was already approved.
    /// </returns>
    /// <remarks>
    /// Dispose the returned operation when its work has ended so that it can be removed from the
    /// coordinator and its completion task can finish.
    /// </remarks>
    public bool TryBeginOperation([NotNullWhen(true)] out GoCarlosOperation? operation)
    {
        lock (_lock)
        {
            if (_closeApproved || _barrierCount > 0 || _activeOperation is not null)
            {
                operation = null;
                return false;
            }

            operation = new GoCarlosOperation(this);
            _activeOperation = operation;
            return true;
        }
    }

    /// <summary>
    /// Requests cancellation of the currently active persistence operation, if one exists.
    /// </summary>
    public void CancelActiveOperation()
    {
        GoCarlosOperation? operation;
        lock (_lock)
        {
            operation = _activeOperation;
        }

        operation?.Cancel();
    }

    /// <summary>
    /// Acquires a barrier that prevents new persistence operations and protects asynchronous UI work.
    /// </summary>
    /// <returns>
    /// A disposable barrier whose <see cref="GoCarlosBarrier.ActivePersistence"/> task completes
    /// after the active persistence operation ends.
    /// </returns>
    /// <remarks>
    /// Dispose the returned barrier when its protected work is complete.
    /// </remarks>
    public GoCarlosBarrier AcquireBarrier()
    {
        lock (_lock)
        {
            _barrierCount++;
            return new GoCarlosBarrier(this, _activeOperation?.Completion ?? Task.CompletedTask);
        }
    }

    /// <summary>
    /// Requests application close, waiting for persistence and one confirmation callback to finish.
    /// </summary>
    /// <param name="confirm">
    /// Callback that determines whether the close should be approved.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when close was approved; otherwise <see langword="false"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="confirm"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Concurrent close requests return <see langword="false"/> while one close request is already
    /// in progress. Close approval is recorded before the temporary barrier is released, preventing
    /// an operation from starting between approval and barrier disposal.
    /// </remarks>
    public async Task<bool> RequestCloseAsync(Func<bool> confirm)
    {
        ArgumentNullException.ThrowIfNull(confirm);

        lock (_lock)
        {
            if (_closeApproved)
            {
                return true;
            }

            if (_closeInProcess)
            {
                return false;
            }

            _closeInProcess = true;
        }

        try
        {
            using GoCarlosBarrier barrier = AcquireBarrier();
            await barrier.ActivePersistence;

            bool approved = confirm();

            // Approval is recorded before the barrier is released,
            // so nothing can start in between.
            lock (_lock)
            {
                _closeApproved = approved;
                _closeInProcess = false;
            }

            return approved;
        }
        catch
        {
            ResetClose();
            throw;
        }
    }

    /// <summary>
    /// Clears close approval and close-in-progress state.
    /// </summary>
    public void ResetClose()
    {
        lock (_lock)
        {
            _closeApproved = false;
            _closeInProcess = false;
        }
    }

    /// <summary>
    /// Replaces the tournament in the supplied state unless closing was already approved.
    /// </summary>
    /// <param name="state">The tournament state to replace.</param>
    /// <param name="replacement">The tournament that becomes the current state.</param>
    /// <returns><see langword="true"/> if the tournament was replaced; otherwise <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="state"/> or <paramref name="replacement"/> is <see langword="null"/>.
    /// </exception>
    public bool TryReplace(ITournamentState state, Tournament replacement, Action? onReplaced = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(replacement);

        bool swapped;
        lock (_lock)
        {
            swapped = !_closeApproved && state.TrySwap(replacement);
        }

        if (swapped)
        {
            onReplaced?.Invoke();
            state.NotifyReplaced(replacement);
        }

        return swapped;
    }

    /// <summary>
    /// Applies a loaded tournament only if it matches the original state and no barrier is held.
    /// </summary>
    /// <param name="state">The tournament state that will receive the loaded tournament.</param>
    /// <param name="loaded">The tournament loaded from persistence.</param>
    /// <param name="original">The tournament state snapshot that must still be current.</param>
    /// <returns><see langword="true"/> if the loaded tournament was applied; otherwise <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="state" />, <paramref name="loaded" />, or <paramref name="original" /> is
    /// <see langword="null"/>.
    /// </exception>
    /// <remarks>
    /// The expected-state check prevents late load completion from replacing a tournament changed
    /// during the load. The barrier check prevents application while protected UI work is active.
    /// </remarks>
    public bool TryApplyLoaded(
        ITournamentState state,
        Tournament loaded,
        Tournament original,
        Action? onApplied = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(loaded);
        ArgumentNullException.ThrowIfNull(original);

        bool swapped;
        lock (_lock)
        {
            swapped = !_closeApproved
                && _barrierCount == 0
                && state.TrySwap(loaded, expected: original);
        }

        if (swapped)
        {
            onApplied?.Invoke();
            state.NotifyReplaced(loaded);
        }

        return swapped;
    }

    /// <summary>
    /// Removes an operation from the coordinator if it is still the active operation.
    /// </summary>
    /// <param name="operation">The operation that has ended.</param>
    internal void EndOperation(GoCarlosOperation operation)
    {
        lock (_lock)
        {
            if (ReferenceEquals(_activeOperation, operation))
            {
                _activeOperation = null;
            }
        }
    }

    /// <summary>
    /// Releases one barrier held by a caller.
    /// </summary>
    internal void ReleaseBarrier()
    {
        lock (_lock)
        {
            if (_barrierCount > 0)
            {
                _barrierCount--;
            }
        }
    }
}
