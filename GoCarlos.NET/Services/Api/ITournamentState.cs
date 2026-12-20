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
using GoCarlos.NET.ViewModels.Records;
using System;

namespace GoCarlos.NET.Services.Api;

/// <summary>
/// Holds the tournament currently open in the application and tells listeners when it changes.
/// View models share one instance, so they always see the same tournament.
/// </summary>
/// <remarks>
/// Replacing the tournament is a two-step protocol: <see cref="TrySwap"/> changes the reference
/// without raising events, and <see cref="NotifyReplaced"/> raises the event afterwards.
/// This lets the caller swap while holding its own lock and notify after releasing it.
/// </remarks>
public interface ITournamentState
{
    /// <summary>
    /// Gets the tournament currently open in the application.
    /// </summary>
    /// <remarks>
    /// The value can change after <see cref="TrySwap"/>, so read it again instead of keeping it
    /// across operations that may replace the tournament.
    /// </remarks>
    Tournament Tournament { get; }

    /// <summary>
    /// Occurs when the tournament is replaced or changed.
    /// </summary>
    /// <remarks>
    /// The event is raised on the thread that called <see cref="NotifyReplaced"/> or <see cref="NotifyChanged"/>.
    /// The event arguments contain the current tournament and the kinds of changes.
    /// </remarks>
    event EventHandler<TournamentStateChangedEventArgs>? TournamentStateChanged;

    /// <summary>
    /// Atomically replaces the tournament <b>without</b> raising <see cref="TournamentStateChanged"/>,
    /// so the caller can do it while holding its own lock. The caller must then call
    /// <see cref="NotifyReplaced"/> after releasing that lock.
    /// </summary>
    /// <remarks>
    /// Application code should not call this directly. Use the persistence coordinator, which follows this protocol.
    /// </remarks>
    /// <param name="replacement">The new tournament.</param>
    /// <param name="expected">
    /// If not <see langword="null"/>, the swap only happens while this is still the current tournament.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if the tournament was replaced; <see langword="false"/> if
    /// <paramref name="expected"/> is no longer current or <paramref name="replacement"/> already is the current tournament.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="replacement"/> is <see langword="null"/>.
    /// </exception>
    bool TrySwap(Tournament replacement, Tournament? expected = null);

    /// <summary>
    /// Raises <see cref="TournamentStateChanged"/> with <see cref="TournamentChangeType.TournamentReplaced"/>
    /// for a replacement made by <see cref="TrySwap"/>.
    /// </summary>
    /// <remarks>
    /// Nothing is raised if <paramref name="tournament"/> has already been replaced again.
    /// The replacement must already have its criteria calculated, because handlers do not recalculate them.
    /// </remarks>
    /// <param name="tournament">
    /// The tournament that was passed to <see cref="TrySwap"/> as the replacement.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="tournament"/> is <see langword="null"/>.
    /// </exception>
    void NotifyReplaced(Tournament tournament);

    /// <summary>
    /// Raises <see cref="TournamentStateChanged"/> for changes made to the current tournament.
    /// </summary>
    /// <remarks>
    /// Nothing is raised when <paramref name="changes"/> is <see cref="TournamentChangeType.None"/>.
    /// </remarks>
    /// <param name="changes">The kinds of changes that were made. Values can be combined.</param>
    void NotifyChanged(TournamentChangeType changes);
}
