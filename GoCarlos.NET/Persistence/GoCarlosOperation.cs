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

using System;
using System.Threading;
using System.Threading.Tasks;

namespace GoCarlos.NET.Persistence;

/// <summary>
/// Represents one active persistence operation and controls its cancellation and completion.
/// </summary>
/// <remarks>
/// The operation is owned by a <see cref="PersistenceCoordinator"/>. Disposing the operation
/// completes it, removes it from the coordinator, and releases its cancellation resources.
/// </remarks>
internal sealed class GoCarlosOperation : IDisposable
{
    private readonly PersistenceCoordinator _owner;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _disposed;

    /// <summary>
    /// Creates an operation owned by the specified persistence coordinator.
    /// </summary>
    /// <param name="owner">The coordinator that tracks and ends this operation.</param>
    internal GoCarlosOperation(PersistenceCoordinator owner) => _owner = owner;

    /// <summary>
    /// Gets the token used to request cancellation of this operation.
    /// </summary>
    public CancellationToken Token => _cancellation.Token;

    /// <summary>
    /// Gets a task that completes when the operation is disposed.
    /// </summary>
    internal Task Completion => _completion.Task;

    /// <summary>
    /// Requests cancellation of this operation.
    /// </summary>
    /// <remarks>
    /// Cancellation is ignored if the operation has already ended and its cancellation source
    /// has been disposed.
    /// </remarks>
    internal void Cancel()
    {
        try
        {
            _cancellation.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    /// <summary>
    /// Ends this operation exactly once, completes its completion task, and releases its resources.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _owner.EndOperation(this);
        _completion.TrySetResult();
        _cancellation.Dispose();
    }
}
