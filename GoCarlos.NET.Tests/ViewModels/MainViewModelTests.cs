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
using GoCarlos.NET.Persistence;
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.Services.Impl;
using GoCarlos.NET.ViewModels;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Reflection;
using System.Windows;

namespace GoCarlos.NET.Tests.ViewModels;

public class MainViewModelTests
{
    [Fact]
    public void GoToAndRefreshRound_RestoresSelectedPairing()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        Pairing pairing = AddPairingToFirstRound(viewModel);
        PairingViewModel oldViewModel = Assert.Single(viewModel.PairingList.PairingData.Cast<PairingViewModel>());
        viewModel.PairingList.SelectedPairing = oldViewModel;

        viewModel.PairingList.SwapColorsCommand.Execute(null);

        PairingViewModel currentViewModel = Assert.Single(viewModel.PairingList.PairingData.Cast<PairingViewModel>());
        Assert.NotSame(oldViewModel, currentViewModel);
        Assert.Same(currentViewModel, viewModel.PairingList.SelectedPairing);
        Assert.Same(pairing, viewModel.PairingList.SelectedPairing!.Pairing);
    }

    [Fact]
    public void GoToAndRefreshRound_DifferentRound_ClearsPairingKeepsPlayer()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.PlayerList.GeneratePlayersCommand.Execute(2);
        PlayerViewModel selectedPlayer = viewModel.PlayerList.PlayerData.Cast<PlayerViewModel>().First();
        Pairing pairing = AddPairingToFirstRound(viewModel);
        viewModel.PairingList.SelectedPairing = Assert.Single(viewModel.PairingList.PairingData.Cast<PairingViewModel>(),
            p => ReferenceEquals(p.Pairing, pairing));
        viewModel.PlayerList.SelectedPlayer = selectedPlayer;

        viewModel.Round.GoToAndRefreshRound(1);

        Assert.Null(viewModel.PairingList.SelectedPairing);
        Assert.False(viewModel.PairingList.HasSelectedPairing);
        Assert.Same(selectedPlayer, viewModel.PlayerList.SelectedPlayer);

        viewModel.Round.GoToAndRefreshRound(0);

        Assert.Null(viewModel.PairingList.SelectedPairing);
    }

    [Fact]
    public void EditPairingResult_RecalculateCrietriaAndWallist()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.PlayerList.GeneratePlayersCommand.Execute(2);
        viewModel.PairingList.MakePairingsCommand.Execute(null);

        PairingViewModel pairingViewModel = Assert.Single(viewModel.PairingList.PairingData.Cast<PairingViewModel>());
        Pairing pairing = pairingViewModel.Pairing;
        viewModel.PairingList.SelectedPairing = pairingViewModel;
        viewModel.Round.IsCurrentRoundCounting = true;

        Assert.Equal(0m, pairing.Black.Points);
        Assert.Equal(0m, pairing.White.Points);

        viewModel.PairingList.EditPairingResultCommand.Execute(pairingViewModel);

        PlayerViewModel selectedPairingViewModel = Assert.Single(viewModel.PlayerList.PlayerData.Cast<PlayerViewModel>(),
            player => ReferenceEquals(player.Player, pairing.Black));

        Assert.Equal(Result.BLACK_WON, pairing.Result);
        Assert.Equal(1m, selectedPairingViewModel.Points);
        Assert.Contains("+", selectedPairingViewModel.R1);

        PlayerViewModel white = Assert.Single(viewModel.PlayerList.PlayerData.Cast<PlayerViewModel>(),
            player => ReferenceEquals(player.Player, pairing.White));
        Assert.Equal(0m, white.Points);
        Assert.Contains("-", white.R1);
        Assert.Same(pairing, viewModel.PairingList.SelectedPairing!.Pairing);
    }

    [Fact]
    public void DeleteSelectedPairing_StaleViewModel_DeletesPairing()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        Pairing pairing = AddPairingToFirstRound(viewModel);
        PairingViewModel staleViewModel = Assert.Single(viewModel.PairingList.PairingData.Cast<PairingViewModel>());
        viewModel.Round.GoToAndRefreshRound(0);
        viewModel.PairingList.SelectedPairing = staleViewModel;

        viewModel.PairingList.DeleteSelectedPairingCommand.Execute(null);

        Assert.DoesNotContain(pairing, viewModel.Tournament.Rounds[0].Pairings);
        Assert.Empty(viewModel.PairingList.PairingData.Cast<PairingViewModel>());
        Assert.Null(viewModel.PairingList.SelectedPairing);
    }

    [Fact]
    public void MakePairings_UnexpectedGeneratorFailure_ShowsErrorAndKeepsViewModelUsable()
    {
        List<string> errors = [];
        MainViewModel viewModel = CreateTestMainViewModel(new FakeTournamentFileService(), _ => { }, errors.Add);
        Player player = CreatePlayer("Test", "Player");
        viewModel.Tournament.Players.Add(player);

        Round round = viewModel.Tournament.Rounds[0];
        round.AddPlayer(player);
        viewModel.Round.GoToAndRefreshRound(0);

        FieldInfo roundsField = typeof(Tournament).GetField("_rounds",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        List<Round> rounds = (List<Round>)roundsField.GetValue(viewModel.Tournament)!;

        rounds[0] = null!;
        viewModel.PairingList.MakePairingsCommand.Execute(null);
        rounds[0] = round;

        Assert.Single(errors);
        Assert.Contains("neočakávaná chyba", errors[0]);
        Assert.Empty(round.Pairings);
        Assert.Single(viewModel.PairingList.UnpairedPlayers.Cast<PlayerViewModel>());
    }

    [Fact]
    public void DeletePairingCommand_DeletesEventSenderInsteadOfSelectedPairing()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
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
        viewModel.Round.GoToAndRefreshRound(0);

        PairingViewModel senderViewModel = viewModel.PairingList.PairingData.Cast<PairingViewModel>()
            .Single(pairing => ReferenceEquals(pairing.Pairing, senderPairing));
        viewModel.PairingList.SelectedPairing = viewModel.PairingList.PairingData.Cast<PairingViewModel>()
            .Single(pairing => ReferenceEquals(pairing.Pairing, selectedPairing));

        senderViewModel.DeletePairingCommand.Execute(null);

        Assert.DoesNotContain(senderPairing, round.Pairings);
        Assert.Contains(selectedPairing, round.Pairings);
    }

    [Fact]
    public void StartNewTournament_ClearsSelectionAndCollections()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.PlayerList.GeneratePlayersCommand.Execute(2);
        AddPairingToFirstRound(viewModel);
        Tournament oldTournament = viewModel.Tournament;
        viewModel.PlayerList.SelectedPlayer = viewModel.PlayerList.PlayerData.Cast<PlayerViewModel>().First();
        viewModel.PairingList.SelectedPairing = viewModel.PairingList.PairingData.Cast<PairingViewModel>().First();

        viewModel.TournamentState.Replace(new Tournament(5));

        Assert.NotSame(oldTournament, viewModel.Tournament);
        Assert.Null(viewModel.PlayerList.SelectedPlayer);
        Assert.Null(viewModel.PairingList.SelectedPairing);
        Assert.False(viewModel.PairingList.HasSelectedPairing);
        Assert.Empty(viewModel.PlayerList.PlayerData.Cast<PlayerViewModel>());
        Assert.Empty(viewModel.PairingList.PairingData.Cast<PairingViewModel>());
        Assert.Empty(viewModel.PairingList.UnpairedPlayers.Cast<PlayerViewModel>());
        Assert.Equal(0, viewModel.Round.CurrentRoundNumber);
    }

    [Fact]
    public async Task SaveTournament_WriteFailure_ShowsError()
    {
        string? error = null;
        MainViewModel viewModel = CreateTestMainViewModel(
            new FakeTournamentFileService(saveAsync: (_) => throw new IOException("Disk is full.")),
            message => error = message);

        await viewModel.SaveTournamentCommand.ExecuteAsync(null);

        Assert.Contains("Nepodarilo sa uložiť turnaj do súboru!", error);
        Assert.Contains("Disk is full.", error);
        Assert.False(viewModel.IsPersistenceOperationInProgress);
        Assert.Equal(string.Empty, viewModel.PersistenceStatus);
        Assert.Equal(100, viewModel.PersistenceProgress);
    }

    [Fact]
    public async Task SaveTournament_Cancellation_ShowsTimeoutError()
    {
        string? error = null;
        MainViewModel viewModel = CreateTestMainViewModel(
            new FakeTournamentFileService(saveAsync: (_) => Task.FromException(new OperationCanceledException())),
            message => error = message);

        await viewModel.SaveTournamentCommand.ExecuteAsync(null);

        Assert.Contains("operácia trvala dlhšie ako 30 sekúnd", error);
        Assert.False(viewModel.IsPersistenceOperationInProgress);
        Assert.Equal(string.Empty, viewModel.PersistenceStatus);
        Assert.Equal(100, viewModel.PersistenceProgress);
    }

    [Fact]
    public async Task SaveTournament_Saves_RecievesSnapshot()
    {
        Tournament? savedTournament = null;
        string? error = null;
        MainViewModel viewModel = CreateTestMainViewModel(
            new FakeTournamentFileService(saveAsync: (saved) =>
            {
                savedTournament = saved;
                return Task.CompletedTask;
            }),
            message => error = message);

        await viewModel.SaveTournamentCommand.ExecuteAsync(null);

        Assert.NotSame(viewModel.Tournament, savedTournament);
        Assert.Equal(viewModel.Tournament.Name, savedTournament?.Name);
        Assert.Equal(viewModel.Tournament.Players.Select(p => p.FullName),
            savedTournament?.Players.Select(p => p.FullName));
        Assert.Equal(viewModel.Tournament.Rounds.Select(r => r.Pairings.Count),
            savedTournament?.Rounds.Select(r => r.Pairings.Count));
        Assert.Equal(viewModel.Tournament.CurrentRound, savedTournament?.CurrentRound);
        Assert.Null(error);
        Assert.False(viewModel.IsPersistenceOperationInProgress);
        Assert.Equal(string.Empty, viewModel.PersistenceStatus);
        Assert.Equal(100, viewModel.PersistenceProgress);
    }

    [Fact]
    public async Task SaveTournament_MutationAfterStartDoesNotChangeSnapshot()
    {
        Tournament? savedTournament = null;
        TaskCompletionSource saveStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource saveCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        MainViewModel viewModel = CreateTestMainViewModel(
            new FakeTournamentFileService(saveAsync: (saved) =>
            {
                savedTournament = saved;
                saveStarted.SetResult();
                return Task.CompletedTask;
            }));

        viewModel.Tournament.Name = "Before save";
        Task save = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        await saveStarted.Task;

        viewModel.Tournament.Name = "After save";
        viewModel.Tournament.Players.Add(CreatePlayer("Added", "After"));

        Assert.NotNull(savedTournament);
        Assert.Equal("Before save", savedTournament.Name);
        Assert.Empty(savedTournament.Players);

        saveCompletion.SetResult();
        await save;
    }

    [Fact]
    public async Task SaveTournament_JsonFailure()
    {
        string? error = null;
        MainViewModel viewModel = CreateTestMainViewModel(
            new FakeTournamentFileService(saveAsync: (_) => Task.FromException(
                new JsonSerializationException("Invalid"))), message => error = message);

        await viewModel.SaveTournamentCommand.ExecuteAsync(null);

        Assert.Contains("Nepodarilo sa pripraviť alebo serializovať turnaj!", error);
        Assert.Contains("Invalid", error);
        Assert.False(viewModel.IsPersistenceOperationInProgress);
        Assert.Equal(string.Empty, viewModel.PersistenceStatus);
        Assert.Equal(100, viewModel.PersistenceProgress);
    }

    [Fact]
    public async Task SaveTournament_IgnoresConcurrentSaveRequests()
    {
        int saveCount = 0;
        TaskCompletionSource saveCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        MainViewModel viewModel = CreateTestMainViewModel(new FakeTournamentFileService(saveAsync: (_) =>
        {
            saveCount++;
            return saveCompletion.Task;
        }));

        Task firstSave = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        Task secondSave = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        saveCompletion.SetResult();
        await Task.WhenAll(firstSave, secondSave);

        Assert.Equal(1, saveCount);
    }

    [Fact]
    public async Task SaveFailure_ReleasesSemaphoreForFollowingLoad()
    {
        int loadCount = 0;
        MainViewModel viewModel = CreateTestMainViewModel(new FakeTournamentFileService(loadAsync: () =>
        {
            loadCount++;
            return Task.FromResult<Tournament?>(null);
        },
        saveAsync: (_) => Task.FromException(new IOException("Disk is full!"))),
        _ => { });

        await viewModel.SaveTournamentCommand.ExecuteAsync(null);
        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Equal(1, loadCount);
    }

    [Fact]
    public async Task WaitForActivePersistenceAsync_WaitsUntilLoadCompletes()
    {
        TaskCompletionSource<Tournament?> loadCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        MainViewModel viewModel = CreateTestMainViewModel(new FakeTournamentFileService(loadAsync: () => loadCompletion.Task));

        Task load = viewModel.LoadTournamentCommand.ExecuteAsync(null);
        Task waitForPersistence = viewModel.WaitForActivePersistenceAsync();

        Assert.False(waitForPersistence.IsCompleted);
        loadCompletion.SetResult(null);
        await Task.WhenAll(load, waitForPersistence);
    }

    [Fact]
    public async Task WaitForActivePersistenceAsync_WaitsUntilSaveCompletes()
    {
        TaskCompletionSource saveCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        MainViewModel viewModel = CreateTestMainViewModel(new FakeTournamentFileService(saveAsync: (_) => saveCompletion.Task));

        Task save = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        Task waitForPersistence = viewModel.WaitForActivePersistenceAsync();

        Assert.False(waitForPersistence.IsCompleted);
        saveCompletion.SetResult();
        await Task.WhenAll(save, waitForPersistence);
    }

    [Fact]
    public async Task WaitForActivePersistenceAsync_WhenIdle_ReturnsCompletedTask()
    {
        MainViewModel viewModel = CreateDefaultViewModel();

        Task waitForPersistence = viewModel.WaitForActivePersistenceAsync();

        await waitForPersistence;
        Assert.True(waitForPersistence.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task LoadTournament_MalformedJson_ShowsErrorAndKeepsCurrentTournament()
    {
        string? error = null;
        MainViewModel viewModel = CreateViewModel("{", message => error = message);
        Tournament originalTournament = viewModel.Tournament;
        viewModel.Round.GoToAndRefreshRound(2);

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Same(originalTournament, viewModel.Tournament);
        Assert.Equal(2, viewModel.Round.CurrentRoundNumber);
        Assert.Contains("Nepodarilo sa načítať turnaj zo súboru!", error);
        Assert.False(viewModel.IsPersistenceOperationInProgress);
        Assert.Equal(string.Empty, viewModel.PersistenceStatus);
        Assert.Equal(100, viewModel.PersistenceProgress);
    }

    [Fact]
    public async Task LoadTournament_OutOfRangeRound_ShowsErrorAndKeepsCurrentTournament()
    {
        string? error = null;
        Tournament invalidTournament = new(2) { CurrentRound = 2 };
        string json = JsonConvert.SerializeObject(invalidTournament, Utils.JsonSerializerSettings);
        MainViewModel viewModel = CreateViewModel(json, message => error = message);
        Tournament originalTournament = viewModel.Tournament;
        viewModel.Round.GoToAndRefreshRound(1);

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Same(originalTournament, viewModel.Tournament);
        Assert.Equal(1, viewModel.Round.CurrentRoundNumber);
        Assert.Contains("Nepodarilo sa načítať turnaj zo súboru!", error);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public async Task LoadTournament_InvalidCriteriaCount_ShowsErrorAndKeepsCurrentTournament(int count)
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
        viewModel.Round.GoToAndRefreshRound(1);

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Same(originalTournament, viewModel.Tournament);
        Assert.Equal(1, viewModel.Round.CurrentRoundNumber);
        Assert.Contains("Nepodarilo sa načítať turnaj zo súboru!", error);
    }

    [Fact]
    public async Task LoadTournament_InvalidPairing_ShowsErrorAndPreservesCurrentViewState()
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

        viewModel.Round.GoToAndRefreshRound(0);

        PairingViewModel selectedPairing = Assert.Single(viewModel.PairingList.PairingData.Cast<PairingViewModel>());
        viewModel.PairingList.SelectedPairing = selectedPairing;
        Tournament originalTournament = viewModel.Tournament;

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Same(originalTournament, viewModel.Tournament);
        Assert.Same(selectedPairing, viewModel.PairingList.SelectedPairing);
        Assert.Same(selectedPairing.Pairing, Assert.Single(viewModel.Tournament.Rounds[0].Pairings));
        Assert.Same(selectedPairing, Assert.Single(viewModel.PairingList.PairingData.Cast<PairingViewModel>()));
        Assert.Contains("Nepodarilo sa načítať turnaj zo súboru!", error);
    }

    [Fact]
    public async Task LoadTournament_ValidFile_RestoresPlayersPairingAndSelectedRound()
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

        viewModel.Round.GoToAndRefreshRound(0);
        viewModel.PlayerList.SelectedPlayer = new PlayerViewModel(viewModel.Tournament, oldBlack);
        viewModel.PairingList.SelectedPairing = Assert.Single(viewModel.PairingList.PairingData.Cast<PairingViewModel>());

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Empty(errors);
        Assert.Null(viewModel.PlayerList.SelectedPlayer);
        Assert.Null(viewModel.PairingList.SelectedPairing);
        Assert.False(viewModel.PairingList.HasSelectedPairing);
        Assert.Equal("Cup", viewModel.Tournament.Name);
        Assert.Equal(1, viewModel.Round.CurrentRoundNumber);
        Assert.Equal(2, viewModel.PlayerList.PlayerData.Cast<PlayerViewModel>().Count());
        Assert.All(viewModel.PlayerList.PlayerData.Cast<PlayerViewModel>(), player => Assert.Equal(1, player.CurrentRound));

        Pairing restoredPairing = Assert.Single(viewModel.Tournament.Rounds[1].Pairings);
        PairingViewModel restoredPairingViewModel = Assert.Single(viewModel.PairingList.PairingData.Cast<PairingViewModel>());
        Assert.Same(restoredPairing, restoredPairingViewModel.Pairing);
        Assert.Empty(viewModel.PairingList.UnpairedPlayers.Cast<PlayerViewModel>());
        Assert.False(viewModel.IsPersistenceOperationInProgress);
        Assert.Equal(string.Empty, viewModel.PersistenceStatus);
        Assert.Equal(100, viewModel.PersistenceProgress);
    }

    [Fact]
    public async Task LoadTournament_IgnoresConcurrentLoadRequests()
    {
        int loadCount = 0;
        TaskCompletionSource<Tournament?> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        MainViewModel viewModel = CreateTestMainViewModel(new FakeTournamentFileService(loadAsync: () =>
        {
            loadCount++;
            return completion.Task;
        }));

        Task firstLoad = viewModel.LoadTournamentCommand.ExecuteAsync(null);
        Task secondLoad = viewModel.LoadTournamentCommand.ExecuteAsync(null);
        completion.SetResult(null);
        await Task.WhenAll(firstLoad, secondLoad);

        Assert.Equal(1, loadCount);
    }

    [Fact]
    public async Task LoadAndSave_IgnoreWhileOtherRunning()
    {
        int loadCount = 0, saveCount = 0;
        TaskCompletionSource<Tournament?> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        MainViewModel viewModel = CreateTestMainViewModel(new FakeTournamentFileService(loadAsync: () =>
        {
            loadCount++;
            return completion.Task;
        },
        saveAsync: (_) =>
        {
            saveCount++;
            return Task.CompletedTask;
        }));

        Task load = viewModel.LoadTournamentCommand.ExecuteAsync(null);
        Task save = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        completion.SetResult(null);
        await Task.WhenAll(load, save);

        Assert.Equal(1, loadCount);
        Assert.Equal(0, saveCount);
    }

    [Fact]
    public async Task LoadFailure_ReleasesSemaphoreForFollowingSave()
    {
        int saveCount = 0;
        MainViewModel viewModel = CreateTestMainViewModel(new FakeTournamentFileService(
            loadAsync: () => Task.FromException<Tournament?>(new IOException("Invalid file!")),
            saveAsync: (_) =>
            {
                saveCount++;
                return Task.CompletedTask;
            }),
            _ => { });

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);
        await viewModel.SaveTournamentCommand.ExecuteAsync(null);

        Assert.Equal(1, saveCount);
    }

    [Fact]
    public async Task LoadException_DoesNotReplaceTournament()
    {
        MainViewModel viewModel = CreateTestMainViewModel(new FakeTournamentFileService(
            loadAsync: () => Task.FromException<Tournament?>(new IOException("Invalid file!"))),
            _ => { });
        Tournament originalTournament = viewModel.Tournament;

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Same(originalTournament, viewModel.Tournament);
    }

    [Fact]
    public void TournamentState_ReplacementUpdatesMainViewModelTournament()
    {
        TournamentState state = new(new Tournament(2));
        MainViewModel viewModel = CreateTestMainViewModel(new FakeTournamentFileService(), state);
        Tournament replacement = new(3);

        state.Replace(replacement);

        Assert.Same(replacement, viewModel.Tournament);
        Assert.Same(state, viewModel.TournamentState);
    }

    [Fact]
    public void PlayerCommands_AreExposedFromVM()
    {
        MainViewModel viewModel = CreateDefaultViewModel();

        Assert.NotNull(viewModel.PlayerList.AddPlayerWindowCommand);
        Assert.NotNull(viewModel.PlayerList.EditSelectedPlayerCommand);
        Assert.NotNull(viewModel.PairingList.DeleteSelectedPairingCommand);
        Assert.NotNull(viewModel.PlayerList.EditPlayerGroupCommand);
        Assert.NotNull(viewModel.PlayerList.GeneratePlayersCommand);
    }

    [Fact]
    public void TournamentSettingsViewModel_IsExposedThroughProps()
    {
        MainViewModel viewModel = CreateDefaultViewModel();

        Assert.NotNull(viewModel.TournamentSettings.GoToSettingsCommand);
        Assert.Equal(Visibility.Visible, viewModel.TournamentSettings.MM);
        Assert.Equal(Visibility.Visible, viewModel.TournamentSettings.SOS);
        Assert.Equal(Visibility.Collapsed, viewModel.TournamentSettings.SOSOS);
        Assert.Equal(Visibility.Visible, viewModel.TournamentSettings.SODOS);
    }

    [Fact]
    public void ExportCommands_DelegateToTournamentExportService()
    {
        TournamentState state = new(new Tournament(2));
        FakeTournamentExportService exportService = new();
        MainViewModel viewModel = CreateTestMainViewModel(exportService, new FakeTournamentFileService(), state);

        viewModel.PlayerList.GeneratePlayersCommand.Execute(2);
        viewModel.PairingList.MakePairingsCommand.Execute(null);

        viewModel.ExportWallistCommand.Execute(null);
        viewModel.ExportPairingCommand.Execute(null);
        viewModel.ExportEgdCommand.Execute(null);

        Assert.Equal(1, exportService.WallistCount);
        Assert.Equal(1, exportService.PairingCount);
        Assert.Equal(1, exportService.EgdCount);
        Assert.Same(state.Tournament, exportService.LastTournament);
    }

    private static Pairing AddPairingToFirstRound(MainViewModel viewModel)
    {
        Round round = viewModel.Tournament.Rounds[0];
        Player black = CreatePlayer("Alice", "Black");
        Player white = CreatePlayer("Bob", "White");

        foreach (Player player in new[] { black, white })
        {
            viewModel.Tournament.Players.Add(player);
            round.AddPlayer(player);
        }

        Pairing pairing = Assert.IsType<Pairing>(round.AddPairing(black, white, 0, true, false));
        viewModel.Round.GoToAndRefreshRound(0);
        return pairing;
    }

    private static MainViewModel CreateDefaultViewModel() =>
        CreateTestMainViewModel(new FakeTournamentFileService(), _ => { });

    private static MainViewModel CreateViewModel(string json, Action<string> showError) =>
        CreateTestMainViewModel(new FakeTournamentFileService(loadAsync: () => Task
            .FromResult<Tournament?>(TournamentPersistence.Deserialize(json))), showError);

    private static Tournament CreateTournamentWithPairing()
    {
        Tournament tournament = new(3)
        {
            Name = "Cup",
            CurrentRound = 1,
        };

        Player black = CreatePlayer("Alice", "Black", 3);
        Player white = CreatePlayer("Bob", "White", 3);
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

    private static Player CreatePlayer(
        string name,
        string lastName,
        sbyte numberOfRounds = 5) => new(new EGD_Data
        {
            Name = name,
            Last_Name = lastName,
            Grade = "1d",
            Gor = "2100",
        }, numberOfRounds);

    private sealed class FakeTournamentFileService(
        Func<Task<Tournament?>>? loadAsync = null,
        Func<Tournament, Task>? saveAsync = null) : ITournamentFileService
    {
        public Task<Tournament?> LoadTournamentAsync() => loadAsync?.Invoke()
            ?? Task.FromResult<Tournament?>(null);
        public Task<Tournament?> LoadTournamentAsync(IProgress<int>? progress)
            => LoadTournamentAsync();
        public Task SaveTournamentAsync(Tournament tournament, IProgress<int>? progress) =>
            saveAsync?.Invoke(TournamentPersistence.CreateSnapshot(tournament).Tournament) ?? Task.CompletedTask;
    }

    private sealed class FakeTournamentExportService : ITournamentExportService
    {
        public int WallistCount { get; private set; }
        public int PairingCount { get; private set; }
        public int EgdCount { get; private set; }
        public Tournament? LastTournament { get; private set; }

        public bool ExportWallist(Tournament tournament, IEnumerable<PlayerViewModel> players)
        {
            LastTournament = tournament;
            WallistCount++;
            return true;
        }

        public bool ExportPairings(Tournament tournament, IEnumerable<PairingViewModel> pairings)
        {
            LastTournament = tournament;
            PairingCount++;
            return true;
        }

        public bool ExportEgd(Tournament tournament, IEnumerable<PlayerViewModel> players)
        {
            LastTournament = tournament;
            EgdCount++;
            return true;
        }
    }

    private static MainViewModel CreateTestMainViewModel(
        ITournamentFileService fileService,
        Action<string>? showPersistenceError = null,
        Action<string>? showPairingError = null,
        Func<string, string, bool>? confirm = null)
    {
        TestDialogService dialogService = new()
        {
            OnError = showPairingError ?? showPersistenceError,
            OnConfirm = confirm
        };

        TournamentState state = new(new Tournament(5));
        IPairingService pairingService = new PairingService(dialogService);
        return new MainViewModel(
            new TournamentExportService(),
            fileService,
            state,
            pairingService,
            dialogService,
            new TestNotificationService(),
            new TestEgdSelectionDialogService(),
            new TestEgdService());
    }

    private static MainViewModel CreateTestMainViewModel(
        ITournamentFileService fileService,
        ITournamentState state) => CreateTestMainViewModel(
            new TournamentExportService(), fileService, state);

    private static MainViewModel CreateTestMainViewModel(
        ITournamentExportService exportService,
        ITournamentFileService fileService,
        ITournamentState state)
    {
        TestDialogService dialogService = new();
        IPairingService pairingService = new PairingService(dialogService);
        return new MainViewModel(
            exportService,
            fileService,
            state,
            pairingService,
            dialogService,
            new TestNotificationService(),
            new TestEgdSelectionDialogService(),
            new TestEgdService());
    }

    [Fact]
    public async Task CanCloseAsync_UsesInjectedDialogService()
    {
        string? receivedMessage = null;
        string? receivedTitle = null;
        MainViewModel viewModel = CreateTestMainViewModel(
            new FakeTournamentFileService(),
            confirm: (message, title) =>
            {
                receivedMessage = message;
                receivedTitle = title;
                return false;
            });

        Assert.False(await viewModel.CanCloseAsync());
        Assert.Contains("Ukončiť program", receivedMessage);
        Assert.Equal("Ukončiť program", receivedTitle);
    }

    [Fact]
    public async Task CanCloseAsync_WaitsForActivePersistenceBeforeConfirmation()
    {
        TaskCompletionSource saveCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool confirmationCalled = false;
        MainViewModel viewModel = CreateTestMainViewModel(
            new FakeTournamentFileService(saveAsync: (_) => saveCompletion.Task),
            confirm: (_, _) =>
            {
                confirmationCalled = true;
                return true;
            });

        Task save = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        Task<bool> closeCheck = viewModel.CanCloseAsync();

        Assert.False(closeCheck.IsCompleted);
        Assert.False(confirmationCalled);

        saveCompletion.SetResult();
        await Task.WhenAll(save, closeCheck);

        Assert.True(await closeCheck);
        Assert.True(confirmationCalled);
    }

    [Fact]
    public void ExitCommand_RaisesCloseRequestedInsteadOfClosingDirectly()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        int closeRequestCount = 0;
        viewModel.CloseRequested += (_, _) => closeRequestCount++;

        viewModel.ExitCommand.Execute(null);

        Assert.Equal(1, closeRequestCount);
    }

    [Fact]
    public async Task CanCloseAsync_PersistenceFailureStillAllowsConfirmationAndReset()
    {
        bool confirmationCalled = false;
        MainViewModel viewModel = CreateTestMainViewModel(
            new FakeTournamentFileService(saveAsync: (_) => Task.FromException(new IOException("Disk is full"))),
            message => { },
            confirm: (_, _) =>
            {
                confirmationCalled = true;
                return false;
            });

        await viewModel.SaveTournamentCommand.ExecuteAsync(null);
        Assert.False(await viewModel.CanCloseAsync());
        Assert.True(confirmationCalled);
    }
}
