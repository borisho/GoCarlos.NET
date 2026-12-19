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
/// Represents a lease that keeps a persistence operation active while its caller performs work.
/// </summary>
/// <remarks>
/// Dispose this object in a <c>using</c> block or when the operation is no longer needed.
/// Disposal atomically releases the barrier held by the owning <see cref="PersistenceCoordinator"/>.
/// </remarks>
internal sealed class GoCarlosBarrier : IDisposable
{
    private readonly PersistenceCoordinator _owner;
    private int _disposed;

    /// <summary>
    /// Creates a barrier associated with a persistence coordinator.
    /// </summary>
    /// <param name="owner">The coordinator that owns this barrier and must receive it on release.</param>
    /// <param name="activePersistence">The persistence task that is active for this lease.</param>
    internal GoCarlosBarrier(PersistenceCoordinator owner, Task activePersistence)
    {
        _owner = owner;
        ActivePersistence = activePersistence;
    }

    /// <summary>
    /// Gets the persistence task that is active while this barrier is held.
    /// </summary>
    /// <remarks>
    /// The task represents the result of the persistence operation. This property does not await or
    /// observe it; callers can await it or observe it explicitly.
    /// </remarks>
    public Task ActivePersistence { get; }

    /// <summary>
    /// Releases this barrier exactly once and returns it to the owning coordinator.
    /// </summary>
    /// <remarks>
    /// Calling <see cref="Dispose"/> repeatedly is safe; only the first call releases the barrier.
    /// </remarks>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _owner.ReleaseBarrier();
    }
}
