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

using GoCarlos.NET.Interfaces;
using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Services;
using GoCarlos.NET.ViewModels;
using Xunit.Sdk;

namespace GoCarlos.NET.Tests.ViewModels;

public class SettingsViewModelTests
{
    [Fact]
    public void SaveAndExit_InvalidNumericFields_LeavesTournamentUnchangedAndWindowOpen()
    {
        List<string> errors = [];
        MainViewModel mainViewModel = new(new NoOpTournamentFileService());
        mainViewModel.GoToAndRefreshRound(3);
        Tournament tournament = mainViewModel.Tournament;
        decimal originalTopGroupBar = tournament.TopGroupBar;
        Criteria originalCriterion = tournament.CriteriaSettings.Criterias[0];
        SettingsViewModel viewModel = new(mainViewModel, errors.Add)
        {
            Name = "Changed name",
            AvoidSameCityPairing = false,
            NumberOfRounds = "invalid",
            HandicapReduction = "-1",
            SuperGroupGap = "invalid",
            TopGroupBar = "invalid",
            BottomGroupBar = "invalid",
            C1 = CriteriaSettings.AllCriteriaDict[CriteriaType.NUL],
        };
        FakeCloseable window = new();

        viewModel.SaveAndExitCommand.Execute(window);

        Assert.Single(errors);
        Assert.Contains("počet kôl", errors[0]);
        Assert.Contains("hendikepu", errors[0]);
        Assert.Contains("SuperGroup", errors[0]);
        Assert.Contains("TopGroup", errors[0]);
        Assert.Contains("BottomGroup", errors[0]);
        Assert.Equal("Turnaj", tournament.Name);
        Assert.True(tournament.AvoidSameCityPairing);
        Assert.Equal(5, tournament.NumberOfRounds);
        Assert.Equal(2, tournament.HandicapReduction);
        Assert.Equal(2m, tournament.SuperGroupGap);
        Assert.Equal(originalTopGroupBar, tournament.TopGroupBar);
        Assert.Equal(0m, tournament.BottomGroupBar);
        Assert.Same(originalCriterion, tournament.CriteriaSettings.Criterias[0]);
        Assert.Equal(3, mainViewModel.CurrentRoundNumber);
        Assert.Equal(0, window.CloseCount);
    }

    [Fact]
    public void SaveAndExit_ValidValues_AppliesSettingsAndClosesWindow()
    {
        MainViewModel mainViewModel = new(new NoOpTournamentFileService());
        mainViewModel.GoToAndRefreshRound(3);
        Tournament tournament = mainViewModel.Tournament;
        SettingsViewModel viewModel = new(mainViewModel, _ => throw new XunitException("Unexpected validation error."))
        {
            Name = "Updated tournament",
            NumberOfRounds = "2",
            HandicapReduction = "0",
            SuperGroupGap = 3.5m.ToString(),
            TopGroupBar = 28m.ToString(),
            BottomGroupBar = 1m.ToString(),
            AvoidSameCityPairing = false,
            HandicapBasedMm = false,
            HandicapMaxNine = false,
            AutomaticTopGroupBar = false,
        };
        FakeCloseable window = new();

        viewModel.SaveAndExitCommand.Execute(window);

        Assert.Equal("Updated tournament", tournament.Name);
        Assert.Equal(2, tournament.NumberOfRounds);
        Assert.Equal(0, tournament.HandicapReduction);
        Assert.Equal(3.5m, tournament.SuperGroupGap);
        Assert.Equal(28m, tournament.TopGroupBar);
        Assert.Equal(1m, tournament.BottomGroupBar);
        Assert.False(tournament.AvoidSameCityPairing);
        Assert.False(tournament.HandicapBasedMm);
        Assert.False(tournament.HandicapMaxNine);
        Assert.False(tournament.AutomaticTopGroupBar);
        Assert.Equal(1, mainViewModel.CurrentRoundNumber);
        Assert.Equal(2, tournament.Rounds.Count);
        Assert.Equal(1, window.CloseCount);
    }

    private sealed class NoOpTournamentFileService : ITournamentFileService
    {
        public Task<Tournament?> LoadTournamentAsync() => Task.FromResult<Tournament?>(null);

        public Task SaveTournamentAsync(Tournament tournament) => Task.CompletedTask;
    }

    private sealed class FakeCloseable : ICloseable
    {
        public int CloseCount { get; private set; }

        public void Close() => CloseCount++;
    }
}
