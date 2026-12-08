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

namespace GoCarlos.NET.Services.Impl;

public sealed class TournamentState(Tournament tournament) : ITournamentState
{
    public Tournament Tournament { get; private set; } = tournament ?? throw new ArgumentNullException(nameof(tournament));

    public event EventHandler<TournamentStateChangedEventArgs>? TournamentStateChanged;

    public void Replace(Tournament tournament)
    {
        ArgumentNullException.ThrowIfNull(tournament);

        if (ReferenceEquals(Tournament, tournament)) return;

        Tournament = tournament;
        NotifyChanged(TournamentChangeType.TournamentReplaced);
    }

    public void NotifyChanged(TournamentChangeType changes)
    {
        if (changes == TournamentChangeType.None) return;
        TournamentStateChanged?.Invoke(this, new TournamentStateChangedEventArgs(Tournament, changes));
    }
}
