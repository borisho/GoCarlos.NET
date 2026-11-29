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
using GoCarlos.NET.ViewModels;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GoCarlos.NET.Tests.ViewModels;

public class MainViewModelTests
{
    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void GoToAndRefreshRound_InvalidRound_DoesNotChangeCurrentRound(sbyte invalidRound)
    {
        MainViewModel viewModel = new();
        viewModel.GoToAndRefreshRound(2);
        viewModel.GoToAndRefreshRound(invalidRound);

        Assert.Equal(2, viewModel.CurrentRoundNumber);
    }

    [Fact]
    public void GoToAndRefreshRound_RoundBeyondConfiguredCount_IsRejectedEvenIfRoundExists()
    {
        MainViewModel viewModel = new();
        viewModel.Tournament.Rounds.Add(new Round(5));
        viewModel.GoToAndRefreshRound(2);

        viewModel.GoToAndRefreshRound(5);

        Assert.Equal(2, viewModel.CurrentRoundNumber);
    }

    [Fact]
    public void CurrentRoundNumber_InvalidAssignment_UsesGuardedNavigation()
    {
        MainViewModel viewModel = new()
        {
            CurrentRoundNumber = 2
        };

        viewModel.CurrentRoundNumber = 5;

        Assert.Equal(2, viewModel.CurrentRoundNumber);
    }

    [Fact]
    public void DeletePairingCommand_DeletesEventSenderInsteadOfSelectedPairing()
    {
        MainViewModel viewModel = new();
        Round round = viewModel.Tournament.Rounds[0];
        Player[] players =
        [
            CreatePlayer("Alice", "Black"),
            CreatePlayer("Bob", "White"),
            CreatePlayer("Carol", "Green"),
            CreatePlayer("Dave", "Brown"),
        ];

        foreach (Player player in players)
        {
            viewModel.Tournament.Players.Add(player);
            round.AddPlayer(player);
        }

        Pairing senderPairing = Assert.IsType<Pairing>(round.AddPairing(players[0], players[1], 0, true, false));
        Pairing selectedPairing = Assert.IsType<Pairing>(round.AddPairing(players[2], players[3], 0, true, false));
        viewModel.GoToAndRefreshRound(0);

        PairingViewModel senderViewModel = viewModel.PairingData.Cast<PairingViewModel>()
            .Single(pairing => ReferenceEquals(pairing.Pairing, senderPairing));
        viewModel.SelectedPairing = viewModel.PairingData.Cast<PairingViewModel>()
            .Single(pairing => ReferenceEquals(pairing.Pairing, selectedPairing));

        senderViewModel.DeletePairingCommand.Execute(new FakeCloseable());

        Assert.DoesNotContain(senderPairing, round.Pairings);
        Assert.Contains(selectedPairing, round.Pairings);
    }

    [Fact]
    public void LoadTournament_MalformedJson_ShowsErrorAndKeepsCurrentTournament()
    {
        string? error = null;
        MainViewModel viewModel = CreateViewModel("{", message => error = message);
        Tournament originalTournament = viewModel.Tournament;
        viewModel.GoToAndRefreshRound(2);

        viewModel.LoadTournamentCommand.Execute(null);

        Assert.Same(originalTournament, viewModel.Tournament);
        Assert.Equal(2, viewModel.CurrentRoundNumber);
        Assert.Contains("Nepodarilo sa načítať turnaj zo súboru!", error);
    }

    [Fact]
    public void LoadTournament_OutOfRangeRound_ShowsErrorAndKeepsCurrentTournament()
    {
        string? error = null;
        Tournament invalidTournament = new(2) { CurrentRound = 2 };
        string json = JsonConvert.SerializeObject(invalidTournament, Utils.JsonSerializerSettings);
        MainViewModel viewModel = CreateViewModel(json, message => error = message);
        Tournament originalTournament = viewModel.Tournament;
        viewModel.GoToAndRefreshRound(1);

        viewModel.LoadTournamentCommand.Execute(null);

        Assert.Same(originalTournament, viewModel.Tournament);
        Assert.Equal(1, viewModel.CurrentRoundNumber);
        Assert.Contains("Nepodarilo sa načítať turnaj zo súboru!", error);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void LoadTournament_InvalidCriteriaCount_ShowsErrorAndKeepsCurrentTournament(int count)
    {
        string? error = null;
        JObject tournamentJson = JObject.Parse(JsonConvert.SerializeObject(new Tournament(2), Utils.JsonSerializerSettings));
        JArray criteriaJson = (JArray)tournamentJson["CriteriaSettings"]!["Criterias"]!;

        while (criteriaJson.Count > count)
        {
            criteriaJson.RemoveAt(criteriaJson.Count - 1);
        }

        while (criteriaJson.Count < count)
        {
            criteriaJson.Add(criteriaJson[criteriaJson.Count - 1].DeepClone());
        }

        MainViewModel viewModel = CreateViewModel(tournamentJson.ToString(), message => error = message);
        Tournament originalTournament = viewModel.Tournament;
        viewModel.GoToAndRefreshRound(1);

        viewModel.LoadTournamentCommand.Execute(null);

        Assert.Same(originalTournament, viewModel.Tournament);
        Assert.Equal(1, viewModel.CurrentRoundNumber);
        Assert.Contains("Nepodarilo sa načítať turnaj zo súboru!", error);
    }

    [Fact]
    public void LoadTournament_InvalidPairing_ShowsErrorAndPreservesCurrentViewState()
    {
        string? error = null;
        Tournament invalidTournament = new(2);
        invalidTournament.Rounds[1].Pairings.Add(null!);
        string json = JsonConvert.SerializeObject(invalidTournament, Utils.JsonSerializerSettings);
        
        MainViewModel viewModel = CreateViewModel(json, message => error = message);
        Player black = CreatePlayer("Open", "Black");
        Player white = CreatePlayer("Open", "White");
        viewModel.Tournament.Players.Add(black);
        viewModel.Tournament.Players.Add(white);
        
        Round activeRound = viewModel.Tournament.Rounds[0];
        activeRound.AddPlayer(black);
        activeRound.AddPlayer(white);
        activeRound.AddPairing(black, white, 0, true, false);
        
        viewModel.GoToAndRefreshRound(0);
        
        PairingViewModel selectedPairing = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());
        viewModel.SelectedPairing = selectedPairing;
        Tournament originalTournament = viewModel.Tournament;

        viewModel.LoadTournamentCommand.Execute(null);

        Assert.Same(originalTournament, viewModel.Tournament);
        Assert.Same(selectedPairing, viewModel.SelectedPairing);
        Assert.Same(selectedPairing.Pairing, Assert.Single(viewModel.Tournament.Rounds[0].Pairings));
        Assert.Same(selectedPairing, Assert.Single(viewModel.PairingData.Cast<PairingViewModel>()));
        Assert.Contains("Nepodarilo sa načítať turnaj zo súboru!", error);
    }

    [Fact]
    public void LoadTournament_ValidFile_RestoresPlayersPairingAndSelectedRound()
    {
        List<string> errors = [];
        Tournament loadedTournament = CreateTournamentWithPairing();
        string json = JsonConvert.SerializeObject(loadedTournament, Utils.JsonSerializerSettings);
        MainViewModel viewModel = CreateViewModel(json, errors.Add);
        
        Player oldBlack = CreatePlayer("Old", "Black");
        Player oldWhite = CreatePlayer("Old", "White");
        viewModel.Tournament.Players.Add(oldBlack);
        viewModel.Tournament.Players.Add(oldWhite);
        
        Round oldRound = viewModel.Tournament.Rounds[0];
        oldRound.AddPlayer(oldBlack);
        oldRound.AddPlayer(oldWhite);
        oldRound.AddPairing(oldBlack, oldWhite, 0, true, false);
        
        viewModel.GoToAndRefreshRound(0);
        viewModel.SelectedPlayer = new PlayerViewModel(viewModel.Tournament, oldBlack);
        viewModel.SelectedPairing = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());

        viewModel.LoadTournamentCommand.Execute(null);

        Assert.Empty(errors);
        Assert.Null(viewModel.SelectedPlayer);
        Assert.Null(viewModel.SelectedPairing);
        Assert.False(viewModel.SelectedPairingIsNull);
        Assert.Equal("Cup", viewModel.Tournament.Name);
        Assert.Equal(1, viewModel.CurrentRoundNumber);
        Assert.Equal(2, viewModel.PlayerData.Cast<PlayerViewModel>().Count());
        Assert.All(viewModel.PlayerData.Cast<PlayerViewModel>(), player => Assert.Equal(1, player.CurrentRound));

        Pairing restoredPairing = Assert.Single(viewModel.Tournament.Rounds[1].Pairings);
        PairingViewModel restoredPairingViewModel = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());
        Assert.Same(restoredPairing, restoredPairingViewModel.Pairing);
        Assert.Empty(viewModel.UnpairedPlayers.Cast<PlayerViewModel>());
    }

    private static MainViewModel CreateViewModel(string json, Action<string> showError) =>
        new(() => json, showError);

    private static Tournament CreateTournamentWithPairing()
    {
        Tournament tournament = new(3)
        {
            Name = "Cup",
            CurrentRound = 1,
        };
        
        Player black = CreatePlayer("Alice", "Black");
        Player white = CreatePlayer("Bob", "White");
        tournament.Players.Add(black);
        tournament.Players.Add(white);

        foreach (Round round in tournament.Rounds)
        {
            round.AddPlayer(black);
            round.AddPlayer(white);
        }

        Pairing pairing = Assert.IsType<Pairing>(tournament.Rounds[1].AddPairing(black, white, 0, true, false));
        pairing.Result = Result.BLACK_WON;
        return tournament;
    }

    private static Player CreatePlayer(string name, string lastName) => new(new EGD_Data
    {
        Name = name,
        Last_Name = lastName,
        Grade = "1d",
        Gor = "2100",
    }, 5);

    private sealed class FakeCloseable : ICloseable
    {
        public void Close() { }
    }
}
