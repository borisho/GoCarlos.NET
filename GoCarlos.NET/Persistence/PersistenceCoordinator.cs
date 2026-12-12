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

internal sealed class PersistenceCoordinator
{
    private readonly Lock _lock = new();

    private GoCarlosOperation? _activeOperation;
    private int _barrierCount;
    private bool _closeApproved;
    private bool _closeInProcess;

    public bool CloseApproved
    {
        get
        {
            lock (_lock) return _closeApproved;
        }
    }

    public bool CloseInProcess
    {
        get
        {
            lock (_lock) return _closeInProcess;
        }
    }

    public bool IsOperationActive
    {
        get
        {
            lock (_lock) return _activeOperation is not null;
        }
    }
    /// <summary>
    /// Starts a load/save operation. Dispose the operation when its work has ended.
    /// </summary>
    /// <param name="operation"></param>
    /// <returns>Returns <c>false</c> if another operation is running, a barrier is held or the
    /// close was approved. Otherwise <c>true</c></returns>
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

    public void CancelActiveOperation()
    {
        GoCarlosOperation? operation;
        lock (_lock) operation = _activeOperation;
        operation?.Cancel();
    }

    public GoCarlosBarrier AcquireBarrier()
    {
        lock (_lock)
        {
            _barrierCount++;
            return new GoCarlosBarrier(this, _activeOperation?.Completion ?? Task.CompletedTask);
        }
    }

    public bool TryReplace(ITournamentState state, Tournament replacement)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(replacement);

        bool swapped;
        lock (_lock) swapped = !_closeApproved && state.TrySwap(replacement);
        if (swapped) state.NotifyReplaced(replacement);
        return swapped;
    }

    public bool TryApplyLoaded(ITournamentState state, Tournament loaded, Tournament original)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(loaded);
        ArgumentNullException.ThrowIfNull(original);

        bool swapped;
        lock (_lock) swapped = !_closeApproved && _barrierCount == 0 
                && state.TrySwap(loaded, expected: original);
        if (swapped) state.NotifyReplaced(loaded);
        return swapped;
    }

    public async Task<bool> RequestCloseAsync(Func<bool> confirm)
    {
        ArgumentNullException.ThrowIfNull(confirm);

        lock (_lock)
        {
            if (_closeApproved) return true;
            if (_closeInProcess) return false;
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

    public void ResetClose()
    {
        lock (_lock)
        {
            _closeApproved = false;
            _closeInProcess = false;
        }
    }

    internal void EndOperation(GoCarlosOperation operation)
    {
        lock (_lock)
        {
            if (ReferenceEquals(_activeOperation, operation))
                _activeOperation = null;
        }
    }

    internal void ReleaseBarrier()
    {
        lock (_lock)
        {
            if (_barrierCount > 0)
                _barrierCount--;
        }
    }
}
