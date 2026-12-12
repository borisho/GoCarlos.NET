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
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Services.Api;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace GoCarlos.NET.ViewModels;

public sealed partial class RoundViewModel : ObservableObject
{
    private readonly ITournamentState _tournamentState;
    private readonly Action<sbyte, sbyte> _refreshRound;
    private IReadOnlyList<RoundMenuItem> _roundMenuItems = [];

    public RoundViewModel(ITournamentState tournamentState, Action<sbyte, sbyte> refreshRound)
    {
        ArgumentNullException.ThrowIfNull(tournamentState);
        ArgumentNullException.ThrowIfNull(refreshRound);

        _tournamentState = tournamentState;
        _refreshRound = refreshRound;
    }

    public sbyte CurrentRoundNumber
    {
        get => _tournamentState.Tournament.CurrentRound;
        set => GoToAndRefreshRound(value);
    }

    public bool CanGoNextRound => CurrentRoundNumber < _tournamentState.Tournament.NumberOfRounds - 1;
    public bool CanGoPreviousRound => CurrentRoundNumber > 0;
    public int DisplayedRoundCount => CurrentRoundNumber + 1;

    public IReadOnlyList<RoundMenuItem> RoundMenuItems
    {
        get
        {
            int count = _tournamentState.Tournament.NumberOfRounds;
            if (_roundMenuItems.Count != count)
            {
                _roundMenuItems = [.. Enumerable.Range(0, count)
                    .Select(i => new RoundMenuItem((sbyte)i, GoToAndRefreshRoundCommand))];
            }
            return _roundMenuItems;
        }
    }

    public bool IsCurrentRoundCounting
    {
        get => _tournamentState.Tournament.CountCurrentRound;
        set
        {
            if (_tournamentState.Tournament.CountCurrentRound == value) return;
            _tournamentState.Tournament.CountCurrentRound = value;
            OnPropertyChanged(nameof(IsCurrentRoundCounting));
            _tournamentState.NotifyChanged(TournamentChangeType.CriteriaChanged
                | TournamentChangeType.RoundChanged);
        }
    }

    [RelayCommand(CanExecute = nameof(CanGoNextRound))]
    private void IncreaseRound() { GoToAndRefreshRound((sbyte)(CurrentRoundNumber + 1)); }

    [RelayCommand(CanExecute = nameof(CanGoPreviousRound))]
    private void DecreaseRound() { GoToAndRefreshRound((sbyte)(CurrentRoundNumber - 1)); }

    [RelayCommand]
    private void CountCurrentRound() => IsCurrentRoundCounting = !IsCurrentRoundCounting;

    [RelayCommand]
    public void GoToAndRefreshRound(sbyte round)
    {
        var t = _tournamentState.Tournament;
        if (round < 0 || round >= t.NumberOfRounds || round >= t.Rounds.Count)
        {
            Debug.WriteLine($"Ignoring invalid round number {round}.");
            return;
        }

        sbyte previousRound = t.CurrentRound;
        t.CurrentRound = round;
        NotifyRoundChanged();
        _refreshRound(round, previousRound);
    }

    public void RefreshCurrentRound()
    {
        var t = _tournamentState.Tournament;
        sbyte lastRound = (sbyte)(Math.Min(t.NumberOfRounds, t.Rounds.Count) - 1);
        if (lastRound < 0) lastRound = 0;
        GoToAndRefreshRound(Math.Clamp(CurrentRoundNumber, (sbyte)0, lastRound));
    }

    public void RefreshTournamentPresentation()
    {
        _roundMenuItems = [];
        NotifyRoundChanged();
    }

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
