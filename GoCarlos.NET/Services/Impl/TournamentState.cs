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
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.ViewModels.Records;
using System;
using System.Threading;

namespace GoCarlos.NET.Services.Impl;

/// <summary>
/// Thread-safe implementation of <see cref="ITournamentState"/>.
/// </summary>
/// <remarks>
/// The tournament can be read and swapped from any thread. Events are raised one at a time,
/// so handlers never run concurrently and always see the changes in order.
/// </remarks>
public sealed class TournamentState : ITournamentState
{
    /// <summary>
    /// Protects <see cref="_tournament"/> during swaps and while an event takes its snapshot.
    /// </summary>
    private readonly Lock _lock = new();

    /// <summary>
    /// Serializes event raising, so a later event cannot overtake an earlier one.
    /// </summary>
    private readonly Lock _notifyLock = new();

    /// <summary>
    /// The current tournament. Written under <see cref="_lock"/>, read with <see cref="Volatile"/>.
    /// </summary>
    private Tournament _tournament;

    /// <summary>
    /// Initializes a new instance of the <see cref="TournamentState"/> class.
    /// </summary>
    /// <param name="tournament">The tournament that is open when the application starts.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="tournament"/> is <see langword="null"/>.
    /// </exception>
    public TournamentState(Tournament tournament)
    {
        ArgumentNullException.ThrowIfNull(tournament);

        _tournament = tournament;
    }

    /// <inheritdoc/>
    public Tournament Tournament => Volatile.Read(ref _tournament);

    /// <inheritdoc/>
    /// <remarks>
    /// Handlers are called while an internal lock is held. A handler may read <see cref="Tournament"/>
    /// or call <see cref="NotifyChanged"/>, but it must not wait for another thread that raises this event.
    /// </remarks>
    public event EventHandler<TournamentStateChangedEventArgs>? TournamentStateChanged;

    /// <inheritdoc/>
    public bool TrySwap(Tournament replacement, Tournament? expected = null)
    {
        ArgumentNullException.ThrowIfNull(replacement);

        lock (_lock)
        {
            if (expected is not null && !ReferenceEquals(_tournament, expected))
            {
                return false;
            }

            if (ReferenceEquals(_tournament, replacement))
            {
                return false;
            }

            _tournament = replacement;
            return true;
        }
    }

    /// <inheritdoc/>
    public void NotifyReplaced(Tournament tournament)
    {
        ArgumentNullException.ThrowIfNull(tournament);
        Raise(TournamentChangeType.TournamentReplaced, tournament);
    }

    /// <inheritdoc/>
    public void NotifyChanged(TournamentChangeType changes)
    {
        if (changes == TournamentChangeType.None)
        {
            return;
        }

        Raise(changes, expected: null);
    }

    /// <summary>
    /// Raises <see cref="TournamentStateChanged"/> for the current tournament.
    /// </summary>
    /// <remarks>
    /// The tournament and the handler list are read together under <see cref="_lock"/>, so the
    /// event arguments always match the tournament at that moment. The event is raised under
    /// <see cref="_notifyLock"/>, which keeps events in order.
    /// </remarks>
    /// <param name="changes">The kinds of changes to report.</param>
    /// <param name="expected">
    /// If not <see langword="null"/>, the event is raised only while this is still the current tournament.
    /// </param>
    private void Raise(TournamentChangeType changes, Tournament? expected)
    {
        lock (_notifyLock)
        {
            Tournament current;
            EventHandler<TournamentStateChangedEventArgs>? handler;
            lock (_lock)
            {
                current = _tournament;
                handler = TournamentStateChanged;
            }

            if (expected is not null && !ReferenceEquals(current, expected))
            {
                return;
            }

            handler?.Invoke(this, new TournamentStateChangedEventArgs(current, changes));
        }
    }
}
