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
using GoCarlos.NET.Services.Impl;
using GoCarlos.NET.ViewModels;
using System.Windows;

namespace GoCarlos.NET.Tests.ViewModels;

public class TournamentSettingsViewModelTests
{
    // Applying settings

    [Fact]
    public void ApplySettings_AppliesTournamentValuesAndRefreshes()
    {
        TournamentState state = new(new Tournament(5));
        int refreshCount = 0;
        TournamentSettingsViewModel viewModel = new(
            state,
            new TestNotificationService(),
            new TestDialogService(),
            () => refreshCount++);
        TournamentSettings settings = TournamentSettings.FromTournament(state.Tournament) with
        {
            Name = "Updated cup",
            NumberOfRounds = 3,
        };

        bool applied = viewModel.ApplySettings(settings);

        Assert.True(applied);
        Assert.Equal("Updated cup", state.Tournament.Name);
        Assert.Equal(3, state.Tournament.NumberOfRounds);
        Assert.Equal(1, refreshCount);
    }

    [Fact]
    public void ApplySettings_RefreshObservesAppliedSettingsAndRounds()
    {
        TournamentState state = new(new Tournament(5));
        TournamentSettings? observed = null;
        int observedRoundCount = 0;
        TournamentSettingsViewModel viewModel = new(
            state,
            new TestNotificationService(),
            new TestDialogService(),
            () =>
            {
                observed = TournamentSettings.FromTournament(state.Tournament);
                observedRoundCount = state.Tournament.Rounds.Count;
            });
        var criterion = CriteriaSettings.AllCriteriaDict[CriteriaType.SSS];
        TournamentSettings settings = TournamentSettings.FromTournament(state.Tournament) with
        {
            Name = "Changed before refresh",
            NumberOfRounds = 3,
            HandicapReduction = 4,
            C1 = criterion,
            C2 = criterion
        };

        bool applied = viewModel.ApplySettings(settings);

        Assert.True(applied);
        Assert.NotNull(observed);
        Assert.Equal(settings, observed);
        Assert.Equal(3, observedRoundCount);
        Assert.Same(criterion, observed.C1);
        Assert.Same(criterion, observed.C2);
    }

    [Fact]
    public void ApplySettings_InvalidSettings_ShowsErrorAndDoesNotRefresh()
    {
        TournamentState state = new(new Tournament(5));
        int refreshCount = 0;
        TestNotificationService notifications = new();
        TournamentSettingsViewModel viewModel = new(
            state,
            notifications,
            new TestDialogService(),
            () => refreshCount++);
        TournamentSettings settings = TournamentSettings.FromTournament(state.Tournament) with
        {
            Name = "",
        };

        bool applied = viewModel.ApplySettings(settings);

        Assert.False(applied);
        Assert.Equal("Turnaj", state.Tournament.Name);
        Assert.Equal(0, refreshCount);
        Assert.Single(notifications.Errors);
        Assert.Contains("nastavenia turnaja", notifications.Errors[0]);
    }

    // Criteria visibility

    [Fact]
    public void CriteriaVisibility_UsesConfiguredCriteria()
    {
        TournamentState state = new(new Tournament(5));
        TournamentSettingsViewModel viewModel = new(
            state,
            new TestNotificationService(),
            new TestDialogService(),
            () => { });

        Assert.Equal(Visibility.Visible, viewModel.MM);
        Assert.Equal(Visibility.Visible, viewModel.SOS);
        Assert.Equal(Visibility.Visible, viewModel.SODOS);
        Assert.Equal(Visibility.Collapsed, viewModel.SOSOS);

        state.Tournament.CriteriaSettings.Criterias[0] =
            CriteriaSettings.AllCriteriaDict[CriteriaType.SSS];

        Assert.Equal(Visibility.Collapsed, viewModel.MM);
        Assert.Equal(Visibility.Visible, viewModel.SOSOS);
    }

    [Fact]
    public void TournamentReplacement_RebuildsCriteriaVisibility()
    {
        TournamentState state = new(new Tournament(5));
        TournamentSettingsViewModel viewModel = new(
            state,
            new TestNotificationService(),
            new TestDialogService(),
            () => { });
        Tournament replacement = new(3);
        replacement.CriteriaSettings.Criterias[0] =
            CriteriaSettings.AllCriteriaDict[CriteriaType.SSS];

        state.Replace(replacement);

        Assert.Equal(Visibility.Collapsed, viewModel.MM);
        Assert.Equal(Visibility.Visible, viewModel.SOSOS);
    }

    // Settings dialog

    [Fact]
    public void GoToSettingsCommand_CreatesDialogViewModelWithApplyCallback()
    {
        TournamentState state = new(new Tournament(5));
        TestDialogService dialogService = new();
        TournamentSettingsViewModel viewModel = new(
            state,
            new TestNotificationService(),
            dialogService,
            () => { });

        viewModel.GoToSettingsCommand.Execute(null);

        SettingsViewModel firstDialogViewModel = Assert.IsType<SettingsViewModel>(
            dialogService.LastSettingsViewModel);
        firstDialogViewModel.Name = "Changed in first dialog";

        viewModel.GoToSettingsCommand.Execute(null);

        SettingsViewModel secondDialogViewModel = Assert.IsType<SettingsViewModel>(
            dialogService.LastSettingsViewModel);
        Assert.NotSame(firstDialogViewModel, secondDialogViewModel);
        Assert.NotNull(secondDialogViewModel.TryApplySettings);
        Assert.Equal("Turnaj", secondDialogViewModel.Name);
    }
}
