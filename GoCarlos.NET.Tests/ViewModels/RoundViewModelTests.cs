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
using GoCarlos.NET.Services.Impl;
using GoCarlos.NET.ViewModels;

namespace GoCarlos.NET.Tests.ViewModels;

public class RoundViewModelTests
{
    // Navigation

    [Fact]
    public void GoToAndRefreshRound_InvalidRound_IsIgnored()
    {
        TournamentState state = new(new Tournament(5));
        int refreshCount = 0;
        RoundViewModel viewModel = new(state, (_, _) => refreshCount++);

        viewModel.GoToAndRefreshRound(2);
        viewModel.GoToAndRefreshRound(-1);

        Assert.Equal((sbyte)2, viewModel.CurrentRoundNumber);
        Assert.Equal(1, refreshCount);
    }

    [Fact]
    public void IncreaseAndDecreaseRound_UpdateCurrentRound()
    {
        TournamentState state = new(new Tournament(3));
        RoundViewModel viewModel = new(state, (_, _) => { });

        Assert.True(viewModel.IncreaseRoundCommand.CanExecute(null));
        Assert.False(viewModel.DecreaseRoundCommand.CanExecute(null));

        viewModel.IncreaseRoundCommand.Execute(null);

        Assert.Equal((sbyte)1, viewModel.CurrentRoundNumber);
        Assert.True(viewModel.DecreaseRoundCommand.CanExecute(null));

        viewModel.DecreaseRoundCommand.Execute(null);

        Assert.Equal((sbyte)0, viewModel.CurrentRoundNumber);
    }

    [Fact]
    public void GoToAndRefreshRound_RoundBeyondConfiguredCount_IsIgnored()
    {
        TournamentState state = new(new Tournament(5));
        RoundViewModel viewModel = new(state, (_, _) => { });

        viewModel.GoToAndRefreshRound(2);
        viewModel.GoToAndRefreshRound(state.Tournament.NumberOfRounds);

        Assert.Equal((sbyte)2, viewModel.CurrentRoundNumber);
    }

    [Fact]
    public void CurrentRoundNumber_InvalidAssignment_IsIgnored()
    {
        TournamentState state = new(new Tournament(5));
        RoundViewModel viewModel = new(state, (_, _) => { })
        {
            CurrentRoundNumber = 2,
        };

        viewModel.CurrentRoundNumber = 5;

        Assert.Equal((sbyte)2, viewModel.CurrentRoundNumber);
    }

    // Round menu

    [Fact]
    public void RoundMenuItems_GenerateOneItemPerRound()
    {
        TournamentState state = new(new Tournament(5));
        RoundViewModel viewModel = new(state, (_, _) => { });

        Assert.Equal(Enumerable.Range(1, 5), viewModel.RoundMenuItems.Select(item => item.Number));

        viewModel.RoundMenuItems[3].Command.Execute(viewModel.RoundMenuItems[3].Index);

        Assert.Equal((sbyte)3, viewModel.CurrentRoundNumber);
    }

    [Fact]
    public void RoundMenuItems_RoundCountChange_RebuildsMenuAndRaisesNotification()
    {
        TournamentState state = new(new Tournament(5));
        RoundViewModel viewModel = new(state, (_, _) => { });
        IReadOnlyList<RoundMenuItem> originalItems = viewModel.RoundMenuItems;
        int roundMenuNotifications = 0;
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(RoundViewModel.RoundMenuItems))
                roundMenuNotifications++;
        };

        state.Tournament.NumberOfRounds = 2;
        viewModel.RefreshCurrentRound();

        Assert.Equal(2, viewModel.RoundMenuItems.Count);
        Assert.NotSame(originalItems, viewModel.RoundMenuItems);
        Assert.True(roundMenuNotifications > 0);
    }

    [Fact]
    public void TournamentReplacement_RebuildsRoundMenu()
    {
        TournamentState state = new(new Tournament(5));
        RoundViewModel viewModel = new(state, (_, _) => { });
        IReadOnlyList<RoundMenuItem> original = viewModel.RoundMenuItems;

        state.Replace(new Tournament(2));

        Assert.NotSame(original, viewModel.RoundMenuItems);
        Assert.Equal(2, viewModel.RoundMenuItems.Count);
        Assert.Equal((sbyte)0, viewModel.CurrentRoundNumber);
    }

    // Refresh and counting

    [Fact]
    public void RefreshCurrentRound_ClampsToAvailableRound()
    {
        TournamentState state = new(new Tournament(5));
        RoundViewModel viewModel = new(state, (_, _) => { });
        viewModel.GoToAndRefreshRound(4);

        state.Tournament.NumberOfRounds = 2;
        viewModel.RefreshCurrentRound();

        Assert.Equal((sbyte)1, viewModel.CurrentRoundNumber);
        Assert.Equal(2, viewModel.RoundMenuItems.Count);
    }

    [Fact]
    public void IsCurrentRoundCounting_Toggle_NotifiesOnceWithoutRoundRefresh()
    {
        TournamentState state = new(new Tournament(5));
        int refreshCount = 0;
        RoundViewModel viewModel = new(state, (_, _) => refreshCount++);
        List<TournamentChangeType> stateChanges = [];
        state.TournamentStateChanged += (_, e) => stateChanges.Add(e.Changes);
        List<string?> propertyChanges = [];
        viewModel.PropertyChanged += (_, e) => propertyChanges.Add(e.PropertyName);

        viewModel.IsCurrentRoundCounting = true;

        Assert.True(state.Tournament.CountCurrentRound);
        Assert.Equal(0, refreshCount);
        TournamentChangeType change = Assert.Single(stateChanges);
        Assert.Equal(
            TournamentChangeType.CriteriaChanged | TournamentChangeType.RoundChanged,
            change);
        Assert.Equal(
            [nameof(RoundViewModel.IsCurrentRoundCounting)],
            propertyChanges);

        viewModel.IsCurrentRoundCounting = true;

        Assert.Single(stateChanges);
        Assert.Single(propertyChanges);
    }
}
