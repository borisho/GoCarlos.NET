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
using System;

namespace GoCarlos.NET.Services.Api;

public interface ITournamentState
{
    Tournament Tournament { get; }

    /// <summary>
    /// Occurs when the tournament state changes.
    /// </summary>
    event EventHandler<TournamentStateChangedEventArgs>? TournamentStateChanged;

    /// <summary>
    /// Atomically swaps the tournament <b>without</b> raising <see cref="TournamentStateChanged"/>,
    /// so the caller can do it while holding its own lock; the caller must then call
    /// <see cref="NotifyReplaced"/> after releasing that lock. Application code should not call
    /// this directly, use the persistence coordinator, which follows this protocol.
    /// </summary>
    /// <param name="replacement">The new tournament.</param>
    /// <param name="expected">If given, the swap only happens while this is still the current tournament.</param>
    /// <returns><c>false</c> if <paramref name="expected"/> is no longer current or
    /// <paramref name="replacement"/> already is the current tournament.</returns>
    bool TrySwap(Tournament replacement, Tournament? expected = null);

    /// <summary>
    /// Raises <see cref="TournamentStateChanged"/> for a replacement made by <see cref="TrySwap"/>
    /// Nothing is raised if <paramref name="tournament"/> has already been replaced again.
    /// The replacement must already have its criteria calculated; handlers do not recalculate them.
    /// </summary>
    /// <param name="tournament"></param>
    void NotifyReplaced(Tournament tournament);

    /// <summary>
    /// Raises <see cref="TournamentStateChanged"/> for changes made to the current tournament.
    /// </summary>
    /// <param name="changes">The types of tournament changes that occurred.</param>
    void NotifyChanged(TournamentChangeType changes);
}
