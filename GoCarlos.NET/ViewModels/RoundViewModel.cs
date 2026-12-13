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

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Services.Api;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace GoCarlos.NET.ViewModels;

/// <summary>
/// View model for switching the current tournament round and for the "count current round" setting.
/// </summary>
/// <remarks>
/// Valid round changes update the tournament and call the supplied refresh callback with the new and previous round.
/// Invalid round numbers are ignored.
/// </remarks>
public sealed partial class RoundViewModel : ObservableObject
{
    private readonly ITournamentState _tournamentState;
    private readonly Action<sbyte, sbyte> _refreshRound;
    private IReadOnlyList<RoundMenuItem> _roundMenuItems = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="RoundViewModel"/> class.
    /// </summary>
    /// <param name="tournamentState">The shared tournament state.</param>
    /// <param name="refreshRound">Called after a valid round change with the new and previous round indices.</param>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    public RoundViewModel(ITournamentState tournamentState, Action<sbyte, sbyte> refreshRound)
    {
        ArgumentNullException.ThrowIfNull(tournamentState);
        ArgumentNullException.ThrowIfNull(refreshRound);

        _tournamentState = tournamentState;
        _refreshRound = refreshRound;
    }

    /// <summary>Gets or sets the zero-based current round index.</summary>
    /// <remarks>An assignment that is outside the configured and available rounds is ignored.</remarks>
    public sbyte CurrentRoundNumber
    {
        get => _tournamentState.Tournament.CurrentRound;
        set => GoToAndRefreshRound(value);
    }

    /// <summary>Gets whether the current round is not the last configured round.</summary>
    public bool CanGoNextRound =>
        CurrentRoundNumber < _tournamentState.Tournament.NumberOfRounds - 1;

    /// <summary>Gets whether the current round is not the first round.</summary>
    public bool CanGoPreviousRound =>
        CurrentRoundNumber > 0;

    /// <summary>Gets the one-based number of the displayed current round.</summary>
    public int DisplayedRoundCount =>
        CurrentRoundNumber + 1;

    /// <summary>
    /// Gets one menu item for each configured round.
    /// </summary>
    /// <remarks>The menu is rebuilt when the configured round count changes or the presentation is refreshed.</remarks>
    public IReadOnlyList<RoundMenuItem> RoundMenuItems
    {
        get
        {
            int count = _tournamentState.Tournament.NumberOfRounds;

            if (_roundMenuItems.Count != count)
            {
                _roundMenuItems =
                [
                    .. Enumerable.Range(0, count)
                        .Select(index => new RoundMenuItem(
                            (sbyte)index,
                            GoToAndRefreshRoundCommand)),
                ];
            }

            return _roundMenuItems;
        }
    }

    /// <summary>Gets or sets whether the current round contributes to criteria calculations.</summary>
    /// <remarks>
    /// Assigning the same value does nothing. A change raises a tournament state change for criteria and round presentation.
    /// </remarks>
    public bool IsCurrentRoundCounting
    {
        get => _tournamentState.Tournament.CountCurrentRound;
        set
        {
            if (_tournamentState.Tournament.CountCurrentRound == value)
                return;

            _tournamentState.Tournament.CountCurrentRound = value;
            OnPropertyChanged(nameof(IsCurrentRoundCounting));
            _tournamentState.NotifyChanged(
                TournamentChangeType.CriteriaChanged
                | TournamentChangeType.RoundChanged);
        }
    }

    /// <summary>Moves to the next round, if it exists.</summary>
    [RelayCommand(CanExecute = nameof(CanGoNextRound))]
    private void IncreaseRound()
    {
        GoToAndRefreshRound((sbyte)(CurrentRoundNumber + 1));
    }

    /// <summary>Moves to the previous round, if it exists.</summary>
    [RelayCommand(CanExecute = nameof(CanGoPreviousRound))]
    private void DecreaseRound()
    {
        GoToAndRefreshRound((sbyte)(CurrentRoundNumber - 1));
    }

    /// <summary>Toggles whether the current round contributes to criteria calculations.</summary>
    [RelayCommand]
    private void CountCurrentRound()
    {
        IsCurrentRoundCounting = !IsCurrentRoundCounting;
    }

    /// <summary>
    /// Changes to <paramref name="round"/> and refreshes the presentation.
    /// </summary>
    /// <param name="round">The zero-based round to select.</param>
    /// <remarks>
    /// Negative rounds, rounds beyond the configured count and rounds not in the tournament's round list are ignored.
    /// </remarks>
    [RelayCommand]
    public void GoToAndRefreshRound(sbyte round)
    {
        Tournament tournament = _tournamentState.Tournament;
        if (round < 0
            || round >= tournament.NumberOfRounds
            || round >= tournament.Rounds.Count)
        {
            Debug.WriteLine($"Ignoring invalid round number {round}.");
            return;
        }

        sbyte previousRound = tournament.CurrentRound;
        tournament.CurrentRound = round;

        NotifyRoundChanged();
        _refreshRound(round, previousRound);
    }

    /// <summary>
    /// Clamps the current round to the rounds that are currently available and refreshes the presentation.
    /// </summary>
    public void RefreshCurrentRound()
    {
        Tournament tournament = _tournamentState.Tournament;
        sbyte lastRound = (sbyte)(Math.Min(
            tournament.NumberOfRounds,
            tournament.Rounds.Count) - 1);

        if (lastRound < 0)
            lastRound = 0;

        GoToAndRefreshRound(Math.Clamp(
            CurrentRoundNumber,
            (sbyte)0,
            lastRound));
    }

    /// <summary>
    /// Clears the cached round menu and refreshes all round navigation properties.
    /// </summary>
    public void RefreshTournamentPresentation()
    {
        _roundMenuItems = [];
        NotifyRoundChanged();
    }

    /// <summary>Raises change notifications and updates navigation command availability.</summary>
    private void NotifyRoundChanged()
    {
        OnPropertyChanged(string.Empty);
        OnPropertyChanged(nameof(RoundMenuItems));
        OnPropertyChanged(nameof(DisplayedRoundCount));
        OnPropertyChanged(nameof(CanGoNextRound));
        OnPropertyChanged(nameof(CanGoPreviousRound));

        IncreaseRoundCommand.NotifyCanExecuteChanged();
        DecreaseRoundCommand.NotifyCanExecuteChanged();
    }
}
