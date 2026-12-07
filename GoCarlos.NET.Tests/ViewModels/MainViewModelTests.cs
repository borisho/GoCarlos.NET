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
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.Services.Impl;
using GoCarlos.NET.ViewModels;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Reflection;

namespace GoCarlos.NET.Tests.ViewModels;

public class MainViewModelTests
{
    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void GoToAndRefreshRound_InvalidRound_DoesNotChangeCurrentRound(sbyte invalidRound)
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.GoToAndRefreshRound(2);
        viewModel.GoToAndRefreshRound(invalidRound);

        Assert.Equal(2, viewModel.CurrentRoundNumber);
    }

    [Fact]
    public void GoToAndRefreshRound_RoundBeyondConfiguredCount_IsRejected()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.GoToAndRefreshRound(2);

        viewModel.GoToAndRefreshRound(viewModel.Tournament.NumberOfRounds);

        Assert.Equal(2, viewModel.CurrentRoundNumber);
    }

    [Fact]
    public void GoToAndRefreshRound_RestoresSelectedPairing()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        Pairing pairing = AddPairingToFirstRound(viewModel);
        PairingViewModel oldViewModel = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());
        viewModel.SelectedPairing = oldViewModel;

        viewModel.SwapColorsCommand.Execute(null);

        PairingViewModel currentViewModel = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());
        Assert.NotSame(oldViewModel, currentViewModel);
        Assert.Same(currentViewModel, viewModel.SelectedPairing);
        Assert.Same(pairing, viewModel.SelectedPairing!.Pairing);
    }

    [Fact]
    public void GoToAndRefreshRound_DifferentRound_ClearsPairingKeepsPlayer()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.GeneratePlayersCommand.Execute(2);
        PlayerViewModel selectedPlayer = viewModel.PlayerData.Cast<PlayerViewModel>().First();
        Pairing pairing = AddPairingToFirstRound(viewModel);
        viewModel.SelectedPairing = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>(),
            p => ReferenceEquals(p.Pairing, pairing));
        viewModel.SelectedPlayer = selectedPlayer;

        viewModel.GoToAndRefreshRound(1);

        Assert.Null(viewModel.SelectedPairing);
        Assert.False(viewModel.HasSelectedPairing);
        Assert.Same(selectedPlayer, viewModel.SelectedPlayer);

        viewModel.GoToAndRefreshRound(0);

        Assert.Null(viewModel.SelectedPairing);
    }

    [Fact]
    public void GoToAndRefreshRound_ClearsSelectedPlayerNotInWallist()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.SelectedPlayer = new PlayerViewModel(viewModel.Tournament, CreatePlayer("Test", "Player"));

        viewModel.GoToAndRefreshRound(0);

        Assert.Null(viewModel.SelectedPairing);
    }

    [Fact]
    public void RoundNavigationCommands_CanExecuteFollowsCurrentRound()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        int increaseChanged = 0, decreaseChanged = 0;
        viewModel.IncreaseRoundCommand.CanExecuteChanged += (_, _) => increaseChanged++;
        viewModel.DecreaseRoundCommand.CanExecuteChanged += (_, _) => decreaseChanged++;

        Assert.True(viewModel.IncreaseRoundCommand.CanExecute(null));
        Assert.False(viewModel.DecreaseRoundCommand.CanExecute(null));

        viewModel.IncreaseRoundCommand.Execute(null);
        Assert.Equal(1, viewModel.CurrentRoundNumber);
        Assert.True(viewModel.DecreaseRoundCommand.CanExecute(null));
        Assert.True(increaseChanged > 0);
        Assert.True(decreaseChanged > 0);

        viewModel.GoToAndRefreshRound(4);
        Assert.False(viewModel.IncreaseRoundCommand.CanExecute(null));
        Assert.True(viewModel.DecreaseRoundCommand.CanExecute(null));
    }

    [Fact]
    public void RefreshCurrentRound_Higher_ClampsToLastRound()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.GoToAndRefreshRound(4);

        viewModel.Tournament.NumberOfRounds = 2;
        viewModel.RefreshCurrentRound();

        Assert.Equal(1, viewModel.CurrentRoundNumber);
        Assert.True(viewModel.CanGoPreviousRound);
        Assert.False(viewModel.CanGoNextRound);
        Assert.Equal(2, viewModel.RoundMenuItems.Count);
    }

    [Fact]
    public void DeleteSelectedPlayer_UnpairedPlayer_RemovesPlayerAndClearsSelection()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.GeneratePlayersCommand.Execute(2);
        PlayerViewModel selected = viewModel.PlayerData.Cast<PlayerViewModel>().First();
        viewModel.SelectedPlayer = selected;

        Assert.True(viewModel.DeleteSelectedPlayerCommand.CanExecute(null));
        viewModel.DeleteSelectedPlayerCommand.Execute(null);

        Assert.Null(viewModel.SelectedPlayer);
        Assert.DoesNotContain(selected.Player, viewModel.Tournament.Players);
        Assert.DoesNotContain(selected, viewModel.PlayerData.Cast<PlayerViewModel>());
        Assert.All(viewModel.Tournament.Rounds, r => Assert.DoesNotContain(selected.Player, r.UnpairedPlayers));
    }

    [Fact]
    public void DeleteSelectedPlayer_PairedPlayer_CannotExecute()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.GeneratePlayersCommand.Execute(2);
        viewModel.MakePairingsCommand.Execute(null);
        Pairing pairing = Assert.Single(viewModel.Tournament.Rounds[0].Pairings);
        PlayerViewModel selected = viewModel.PlayerData.Cast<PlayerViewModel>().First();
        viewModel.SelectedPlayer = selected;

        Assert.False(viewModel.DeleteSelectedPlayerCommand.CanExecute(null));
        viewModel.DeleteSelectedPlayerCommand.Execute(null);

        Assert.Same(selected, viewModel.SelectedPlayer);
        Assert.Contains(selected.Player, viewModel.Tournament.Players);
        Assert.Contains(pairing, viewModel.Tournament.Rounds[0].Pairings);
    }

    [Fact]
    public void DeleteSelectedPlayer_PairingUpdatesSubscriber()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.GeneratePlayersCommand.Execute(2);
        viewModel.SelectedPlayer = viewModel.PlayerData.Cast<PlayerViewModel>().First();
        int canExecuteChanged = 0;
        viewModel.DeleteSelectedPlayerCommand.CanExecuteChanged += (_, _) => canExecuteChanged++;

        viewModel.MakePairingsCommand.Execute(null);

        Assert.True(canExecuteChanged > 0);
        Assert.False(viewModel.DeleteSelectedPlayerCommand.CanExecute(null));
    }

    [Fact]
    public void EditPairingResult_KeepsSelection()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        AddPairingToFirstRound(viewModel);
        viewModel.SelectedPairing = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());

        PairingViewModel pvm = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());

        viewModel.EditPairingResultCommand.Execute(pvm);
        viewModel.EditPairingResultCommand.Execute(pvm);

        Assert.False(viewModel.EditPairingResultCommand.CanExecute(null));
        Assert.True(viewModel.EditPairingResultCommand.CanExecute(pvm));

        viewModel.SelectedPairing = null;
        Assert.False(viewModel.EditPairingResultCommand.CanExecute(null));

        viewModel.SelectedPairing = pvm;
        Assert.True(viewModel.EditPairingResultCommand.CanExecute(pvm));
    }

    [Fact]
    public void EditPairingResult_NullOrByePairing_CannotExecute()
    {
        MainViewModel viewModel = CreateDefaultViewModel();

        Assert.False(viewModel.EditPairingResultCommand.CanExecute(null));

        Player black = CreatePlayer("Alice", "Black");
        Player bye = new() { Group = Group.Bye };
        Pairing pairing = new(black, bye, 0, string.Empty, 0)
        {
            Result = Result.BLACK_WON
        };
        PairingViewModel byeViewModel = new(pairing);

        Assert.False(viewModel.EditPairingResultCommand.CanExecute(byeViewModel));
        viewModel.EditPairingResultCommand.Execute(byeViewModel);

        Assert.Equal(Result.BLACK_WON, pairing.Result);
    }

    [Fact]
    public void EditPairingResult_CyclesThroughAllResults()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        AddPairingToFirstRound(viewModel);
        PairingViewModel pairing = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());

        Result[] expected =
        [
            Result.BLACK_WON,
            Result.WHITE_WON,
            Result.DRAW,
            Result.BOTH_WON,
            Result.BOTH_LOST,
            Result.NONE,
            Result.BLACK_WON
        ];

        Assert.Equal(Result.NONE, pairing.Pairing.Result);

        foreach (Result result in expected)
        {
            viewModel.EditPairingResultCommand.Execute(pairing);
            Assert.Equal(result, pairing.Pairing.Result);
        }
    }

    [Fact]
    public void EditPairingResult_RecalculateCrietriaAndWallist()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.GeneratePlayersCommand.Execute(2);
        viewModel.MakePairingsCommand.Execute(null);

        PairingViewModel pairingViewModel = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());
        Pairing pairing = pairingViewModel.Pairing;
        viewModel.SelectedPairing = pairingViewModel;
        viewModel.IsCurrentRoundCounting = true;

        Assert.Equal(0m, pairing.Black.Points);
        Assert.Equal(0m, pairing.White.Points);

        viewModel.EditPairingResultCommand.Execute(pairingViewModel);

        PlayerViewModel selectedPairingViewModel = Assert.Single(viewModel.PlayerData.Cast<PlayerViewModel>(),
            player => ReferenceEquals(player.Player, pairing.Black));

        Assert.Equal(Result.BLACK_WON, pairing.Result);
        Assert.Equal(1m, selectedPairingViewModel.Points);
        Assert.Contains("+", selectedPairingViewModel.R1);

        PlayerViewModel white = Assert.Single(viewModel.PlayerData.Cast<PlayerViewModel>(),
            player => ReferenceEquals(player.Player, pairing.White));
        Assert.Equal(0m, white.Points);
        Assert.Contains("-", white.R1);
        Assert.Same(pairing, viewModel.SelectedPairing!.Pairing);
    }

    [Fact]
    public void DeleteSelectedPairing_StaleViewModel_DeletesPairing()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        Pairing pairing = AddPairingToFirstRound(viewModel);
        PairingViewModel staleViewModel = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());
        viewModel.GoToAndRefreshRound(0);
        viewModel.SelectedPairing = staleViewModel;

        viewModel.DeleteSelectedPairingCommand.Execute(null);

        Assert.DoesNotContain(pairing, viewModel.Tournament.Rounds[0].Pairings);
        Assert.Empty(viewModel.PairingData.Cast<PairingViewModel>());
        Assert.Null(viewModel.SelectedPairing);
    }



    [Fact]
    public void CurrentRoundNumber_InvalidAssignment_UsesGuardedNavigation()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.CurrentRoundNumber = 2;

        viewModel.CurrentRoundNumber = 5;

        Assert.Equal(2, viewModel.CurrentRoundNumber);
    }

    [Fact]
    public void RoundMenuItems_OneItemPerRound_NavigatesToRound()
    {
        MainViewModel viewModel = CreateDefaultViewModel();

        IReadOnlyList<RoundMenuItem> items = viewModel.RoundMenuItems;

        Assert.Equal(Enumerable.Range(1, 5), items.Select(i => i.Number));
        Assert.Same(items, viewModel.RoundMenuItems);

        items[3].Command.Execute(items[3].Index);

        Assert.Equal(3, viewModel.CurrentRoundNumber);
    }

    [Fact]
    public void RoundMenuItems_RoundCountChange_NotifiesOnChange()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        IReadOnlyList<RoundMenuItem> originalItems = viewModel.RoundMenuItems;
        int roundMenuNotifications = 0;
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.RoundMenuItems))
            {
                roundMenuNotifications++;
            }
        };

        viewModel.Tournament.NumberOfRounds = 2;
        viewModel.RefreshCurrentRound();

        Assert.Equal(2, viewModel.RoundMenuItems.Count);
        Assert.NotSame(originalItems, viewModel.RoundMenuItems);
        Assert.True(roundMenuNotifications > 0);
    }

    [Fact]
    public void MakePairings_UnexpectedGeneratorFailure_ShowsErrorAndKeepsViewModelUsable()
    {
        List<string> errors = [];
        MainViewModel viewModel = new(new FakeTournamentFileService(), _ => { }, errors.Add);
        Player player = CreatePlayer("Test", "Player");
        viewModel.Tournament.Players.Add(player);

        Round round = viewModel.Tournament.Rounds[0];
        round.AddPlayer(player);
        viewModel.GoToAndRefreshRound(0);

        FieldInfo roundsField = typeof(Tournament).GetField("_rounds",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        List<Round> rounds = (List<Round>)roundsField.GetValue(viewModel.Tournament)!;

        rounds[0] = null!;
        viewModel.MakePairingsCommand.Execute(null);
        rounds[0] = round;

        Assert.Single(errors);
        Assert.Contains("neočakávaná chyba", errors[0]);
        Assert.Empty(round.Pairings);
        Assert.Single(viewModel.UnpairedPlayers.Cast<PlayerViewModel>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData(42)]
    public void MakePairingSelection_NonListParam(object? parameter)
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.GeneratePlayersCommand.Execute(2);

        viewModel.MakePairingSelectionCommand.Execute(parameter);

        Assert.Empty(viewModel.Tournament.Rounds[0].Pairings);
    }

    [Fact]
    public void MakePairingSelection_List_Pairs()
    {
        List<string> errors = [];
        MainViewModel viewModel = new(new FakeTournamentFileService(), errors.Add, errors.Add);
        viewModel.GeneratePlayersCommand.Execute(4);
        List<PlayerViewModel> selection = [.. viewModel.UnpairedPlayers.Cast<PlayerViewModel>().Take(2)];

        viewModel.MakePairingSelectionCommand.Execute(selection);

        Assert.Empty(errors);
        Pairing pairing = Assert.Single(viewModel.Tournament.Rounds[0].Pairings);
        Assert.Contains(pairing.Black, selection.Select(p => p.Player));
        Assert.Contains(pairing.White, selection.Select(p => p.Player));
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
    public void DeleteSelectedPairing_PlayersAreInUnpairedList()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        Pairing pairing = AddPairingToFirstRound(viewModel);
        viewModel.SelectedPairing = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());

        viewModel.DeleteSelectedPairingCommand.Execute(null);

        List<Player> unpaired = [.. viewModel.UnpairedPlayers.Cast<PlayerViewModel>().Select(p => p.Player)];
        Assert.Equal(2, unpaired.Count);
        Assert.Contains(pairing.Black, unpaired);
        Assert.Contains(pairing.White, unpaired);
        Assert.Empty(viewModel.PairingData.Cast<PairingViewModel>());
    }

    [Fact]
    public void StartNewTournament_ClearsSelectionAndCollections()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.GeneratePlayersCommand.Execute(2);
        AddPairingToFirstRound(viewModel);
        Tournament oldTournament = viewModel.Tournament;
        viewModel.SelectedPlayer = viewModel.PlayerData.Cast<PlayerViewModel>().First();
        viewModel.SelectedPairing = viewModel.PairingData.Cast<PairingViewModel>().First();

        viewModel.StartNewTournament();

        Assert.NotSame(oldTournament, viewModel.Tournament);
        Assert.Null(viewModel.SelectedPlayer);
        Assert.Null(viewModel.SelectedPairing);
        Assert.False(viewModel.HasSelectedPairing);
        Assert.Empty(viewModel.PlayerData.Cast<PlayerViewModel>());
        Assert.Empty(viewModel.PairingData.Cast<PairingViewModel>());
        Assert.Empty(viewModel.UnpairedPlayers.Cast<PairingViewModel>());
        Assert.Equal(0, viewModel.CurrentRoundNumber);
    }

    [Fact]
    public async Task SaveTournament_WriteFailure_ShowsError()
    {
        string? error = null;
        MainViewModel viewModel = new(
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
        MainViewModel viewModel = new(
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
        MainViewModel viewModel = new(
            new FakeTournamentFileService(saveAsync: (saved) => {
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
        MainViewModel viewModel = new(
            new FakeTournamentFileService(saveAsync: (saved) => {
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
        MainViewModel viewModel = new(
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
        MainViewModel viewModel = new(new FakeTournamentFileService(saveAsync: (_) =>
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
        MainViewModel viewModel = new(new FakeTournamentFileService(loadAsync: () =>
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
        MainViewModel viewModel = new(new FakeTournamentFileService(loadAsync: () => loadCompletion.Task));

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
        MainViewModel viewModel = new(new FakeTournamentFileService(saveAsync: (_) => saveCompletion.Task));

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
        viewModel.GoToAndRefreshRound(2);

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Same(originalTournament, viewModel.Tournament);
        Assert.Equal(2, viewModel.CurrentRoundNumber);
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
        viewModel.GoToAndRefreshRound(1);

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Same(originalTournament, viewModel.Tournament);
        Assert.Equal(1, viewModel.CurrentRoundNumber);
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
        viewModel.GoToAndRefreshRound(1);

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Same(originalTournament, viewModel.Tournament);
        Assert.Equal(1, viewModel.CurrentRoundNumber);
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

        viewModel.GoToAndRefreshRound(0);

        PairingViewModel selectedPairing = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());
        viewModel.SelectedPairing = selectedPairing;
        Tournament originalTournament = viewModel.Tournament;

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Same(originalTournament, viewModel.Tournament);
        Assert.Same(selectedPairing, viewModel.SelectedPairing);
        Assert.Same(selectedPairing.Pairing, Assert.Single(viewModel.Tournament.Rounds[0].Pairings));
        Assert.Same(selectedPairing, Assert.Single(viewModel.PairingData.Cast<PairingViewModel>()));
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

        viewModel.GoToAndRefreshRound(0);
        viewModel.SelectedPlayer = new PlayerViewModel(viewModel.Tournament, oldBlack);
        viewModel.SelectedPairing = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Empty(errors);
        Assert.Null(viewModel.SelectedPlayer);
        Assert.Null(viewModel.SelectedPairing);
        Assert.False(viewModel.HasSelectedPairing);
        Assert.Equal("Cup", viewModel.Tournament.Name);
        Assert.Equal(1, viewModel.CurrentRoundNumber);
        Assert.Equal(2, viewModel.PlayerData.Cast<PlayerViewModel>().Count());
        Assert.All(viewModel.PlayerData.Cast<PlayerViewModel>(), player => Assert.Equal(1, player.CurrentRound));

        Pairing restoredPairing = Assert.Single(viewModel.Tournament.Rounds[1].Pairings);
        PairingViewModel restoredPairingViewModel = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());
        Assert.Same(restoredPairing, restoredPairingViewModel.Pairing);
        Assert.Empty(viewModel.UnpairedPlayers.Cast<PlayerViewModel>());
        Assert.False(viewModel.IsPersistenceOperationInProgress);
        Assert.Equal(string.Empty, viewModel.PersistenceStatus);
        Assert.Equal(100, viewModel.PersistenceProgress);
    }

    [Fact]
    public async Task LoadTournament_IgnoresConcurrentLoadRequests()
    {
        int loadCount = 0;
        TaskCompletionSource<Tournament?> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        MainViewModel viewModel = new(new FakeTournamentFileService(loadAsync: () =>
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
        MainViewModel viewModel = new(new FakeTournamentFileService(loadAsync: () =>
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
        MainViewModel viewModel = new(new FakeTournamentFileService(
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
        MainViewModel viewModel = new(new FakeTournamentFileService(
            loadAsync: () => Task.FromException<Tournament?>(new IOException("Invalid file!"))),
            _ => { });
        Tournament originalTournament = viewModel.Tournament;

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Same(originalTournament, viewModel.Tournament);
    }

    [Fact]
    public void DropPairings_RemovesPairingsAndRestoresUnpairedPlayers()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.GeneratePlayersCommand.Execute(2);
        viewModel.MakePairingsCommand.Execute(null);

        Pairing pairing = Assert.Single(viewModel.Tournament.Rounds[0].Pairings);
        viewModel.SelectedPairing = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());

        viewModel.DropPairingsCommand.Execute(null);

        Assert.Empty(viewModel.Tournament.Rounds[0].Pairings);
        Assert.Empty(viewModel.PairingData.Cast<PairingViewModel>());
        Assert.Null(viewModel.SelectedPairing);
        Assert.Equal(2, viewModel.UnpairedPlayers.Cast<PlayerViewModel>().Count());
        Assert.Contains(pairing.Black, viewModel.UnpairedPlayers.Cast<PlayerViewModel>()
            .Select(p => p.Player));
        Assert.Contains(pairing.White, viewModel.UnpairedPlayers.Cast<PlayerViewModel>()
            .Select(p => p.Player));
    }

    [Fact]
    public void TournamentState_ReplacementUpdatesMainViewModelTournament()
    {
        TournamentState state = new(new Tournament(2));
        MainViewModel viewModel = new(new FakeTournamentFileService(), state);
        Tournament replacement = new(3);

        state.Replace(replacement);

        Assert.Same(replacement, viewModel.Tournament);
        Assert.Same(state, viewModel.TournamentState);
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
        viewModel.GoToAndRefreshRound(0);
        return pairing;
    }

    private static MainViewModel CreateDefaultViewModel() =>
        new(new FakeTournamentFileService(), _ => { });

    private static MainViewModel CreateViewModel(string json, Action<string> showError) =>
        new(new FakeTournamentFileService(loadAsync: () => Task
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

    private sealed class FakeCloseable : ICloseable
    {
        public void Close() { }
    }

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
}
