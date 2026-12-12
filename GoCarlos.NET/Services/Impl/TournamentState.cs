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
using GoCarlos.NET.Models.Records;
using GoCarlos.NET.Services.Api;
using System;
using System.Threading;

namespace GoCarlos.NET.Services.Impl;

public sealed class TournamentState : ITournamentState
{
    private readonly Lock _lock = new();
    private readonly Lock _notifyLock = new();
    private Tournament _tournament;
    public TournamentState(Tournament tournament)
    {
        ArgumentNullException.ThrowIfNull(tournament);
        _tournament = tournament;
    }
    public Tournament Tournament => Volatile.Read(ref _tournament);

    public event EventHandler<TournamentStateChangedEventArgs>? TournamentStateChanged;

    public bool TrySwap(Tournament replacement, Tournament? expected = null)
    {
        ArgumentNullException.ThrowIfNull(replacement);

        lock (_lock)
        {
            if (expected is not null && !ReferenceEquals(_tournament, expected)) return false;
            if (ReferenceEquals(_tournament, replacement)) return false;
            _tournament = replacement;
            return true;
        }
    }

    public void NotifyReplaced(Tournament tournament)
    {
        ArgumentNullException.ThrowIfNull(tournament);
        Raise(TournamentChangeType.TournamentReplaced, tournament);
    }

    public void NotifyChanged(TournamentChangeType changes)
    {
        if (changes == TournamentChangeType.None) return;
        Raise(changes, expected: null);
    }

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

            if (expected is not null && !ReferenceEquals(current, expected)) return;
            handler?.Invoke(this, new TournamentStateChangedEventArgs(current, changes));
        }
    }
}
