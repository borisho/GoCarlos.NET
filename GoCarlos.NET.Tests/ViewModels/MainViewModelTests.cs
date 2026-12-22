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
using GoCarlos.NET.Persistence;
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.Services.Impl;
using GoCarlos.NET.Tests.Services;
using GoCarlos.NET.ViewModels;
using GoCarlos.NET.ViewModels.Records;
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
    public void ApplySettings_FewerRoundsThanCurrentRound_ClampsRoundAndRefreshes()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.Round.GoToAndRefreshRound(4);
        TournamentSettings settings = TournamentSettings.FromTournament(viewModel.Tournament) with
        {
            NumberOfRounds = 2
        };
        bool roundMenuNotified = false;
        viewModel.Round.PropertyChanged += (_, e) =>
            roundMenuNotified |= e.PropertyName == nameof(RoundViewModel.RoundMenuItems);

        bool applied = viewModel.TournamentSettings.ApplySettings(settings);

        Assert.True(applied);
        Assert.True(roundMenuNotified);
        Assert.Equal((sbyte)1, viewModel.Tournament.CurrentRound);
        Assert.Equal((sbyte)1, viewModel.Round.CurrentRoundNumber);
        Assert.Equal(2, viewModel.Round.RoundMenuItems.Count);
        Assert.False(viewModel.Round.IncreaseRoundCommand.CanExecute(null));
        Assert.Contains("Kolo 2", viewModel.Title);
    }

    [Fact]
    public void AutomaticTopBar_RefreshesAfterSettingsPlayerAndGroupChanges()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        Player normal = new() { Group = Group.Default, StartScore = 3 };
        Player top = new() { Group = Group.TopGroup };
        viewModel.PlayerList.AddPlayer(normal);
        viewModel.PlayerList.AddPlayer(top);
        viewModel.TournamentState.NotifyChanged(TournamentChangeType.PlayersChanged);
        PlayerViewModel topViewModel = Assert.Single(viewModel.PlayerList.Players, p => ReferenceEquals(p.Player, top));
        int bindingRefreshes = 0;
        topViewModel.PropertyChanged += (_, e) =>
        {
            if (string.IsNullOrEmpty(e.PropertyName)) bindingRefreshes++;
        };

        bool applied = viewModel.TournamentSettings.ApplySettings(
            TournamentSettings.FromTournament(viewModel.Tournament) with { BottomGroupBar = 5m });

        Assert.True(applied);
        Assert.Equal(6m, viewModel.Tournament.TopGroupBar);
        Assert.Equal(5m, normal.Score);
        Assert.Equal(7m, topViewModel.Score);
        Assert.True(bindingRefreshes > 0);

        normal.StartScore = 20;
        viewModel.TournamentState.NotifyChanged(TournamentChangeType.PlayersChanged);
        Assert.Equal(20m, viewModel.Tournament.TopGroupBar);
        Assert.Equal(21m, topViewModel.Score);

        viewModel.PlayerList.SelectedPlayer = Assert.Single(viewModel.PlayerList
            .Players, p => ReferenceEquals(p.Player, normal));
        viewModel.PlayerList.EditPlayerGroupCommand.Execute(null);
        Assert.Equal(Group.SuperGroup, normal.Group);
        Assert.Equal(6m, viewModel.Tournament.TopGroupBar);
        Assert.Equal(7m, topViewModel.Score);
    }

    [Fact]
    public void AutomaticTopBar_DeletingLastDefaultPlayerUsesFloor()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        viewModel.Tournament.BottomGroupBar = 5m;
        Player normal = new() { Group = Group.Default, StartScore = 20 };
        viewModel.PlayerList.AddPlayer(normal);
        viewModel.TournamentState.NotifyChanged(TournamentChangeType.PlayersChanged);
        viewModel.PlayerList.SelectedPlayer = Assert.Single(viewModel.PlayerList.Players);

        viewModel.PlayerList.DeleteSelectedPlayerCommand.Execute(null);

        Assert.Empty(viewModel.Tournament.Players);
        Assert.Equal(6m, viewModel.Tournament.TopGroupBar);
    }

    [Fact]
    public void TournamentReplacement_RecalculatesAutomaticBar()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        Player top = new() { Group = Group.TopGroup };
        Tournament replacement = new(3) { BottomGroupBar = 5m, TopGroupBar = 0m, Players = [top] };

        viewModel.TournamentState.Replace(replacement);

        Assert.Equal(6m, replacement.TopGroupBar);
        Assert.Equal(7m, top.Score);
        Assert.Equal(7m, Assert.Single(viewModel.PlayerList.Players).Score);
    }

    [Fact]
    public void ToggleCountCurrentRound_RefreshesPresentationOnceAndKeepsSelection()
    {
        MainViewModel viewModel = CreateDefaultViewModel();
        Pairing pairing = AddPairingToFirstRound(viewModel);
        viewModel.PairingList.SelectedPairing = Assert.Single(viewModel.PairingList.PairingData.Cast<PairingViewModel>());
        int fullRefreshCount = 0;
        viewModel.PropertyChanged += (_, e) =>
        {
            // CallPropertyChangedEvent raises string.Empty once per RefreshPresentation.
            if (e.PropertyName == string.Empty) fullRefreshCount++;
        };

        viewModel.Round.CountCurrentRoundCommand.Execute(null);

        Assert.True(viewModel.Tournament.CountCurrentRound);
        Assert.Equal(1, fullRefreshCount);
        Assert.Same(pairing, viewModel.PairingList.SelectedPairing?.Pairing);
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
    public async Task LoadTournament_MalformedJson_ShowsErrorAndKeepsCurrentTournament()
    {
        string? error = null;
        MainViewModel viewModel = CreateViewModel("{", message => error = message);
        Tournament originalTournament = viewModel.Tournament;
        viewModel.Round.GoToAndRefreshRound(2);

        await viewModel.Persistence.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Same(originalTournament, viewModel.Tournament);
        Assert.Equal(2, viewModel.Round.CurrentRoundNumber);
        Assert.Contains("Nepodarilo sa načítať turnaj zo súboru!", error);
        Assert.False(viewModel.Persistence.IsPersistenceOperationInProgress);
        Assert.Equal(string.Empty, viewModel.Persistence.PersistenceStatus);
        Assert.Equal(100, viewModel.Persistence.PersistenceProgress);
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

        await viewModel.Persistence.LoadTournamentCommand.ExecuteAsync(null);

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

        await viewModel.Persistence.LoadTournamentCommand.ExecuteAsync(null);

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

        await viewModel.Persistence.LoadTournamentCommand.ExecuteAsync(null);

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

        await viewModel.Persistence.LoadTournamentCommand.ExecuteAsync(null);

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
        Assert.False(viewModel.Persistence.IsPersistenceOperationInProgress);
        Assert.Equal(string.Empty, viewModel.Persistence.PersistenceStatus);
        Assert.Equal(100, viewModel.Persistence.PersistenceProgress);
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
        Assert.Same(state, viewModel.Persistence.TournamentState);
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
        sbyte numberOfRounds = 5) => TestExtensions.CreatePlayer(name, lastName, numberOfRounds);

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
        TestDialogService dialogService = new();
        TestNotificationService notificationService = new()
        {
            OnError = showPairingError ?? showPersistenceError,
            OnConfirm = confirm
        };

        TournamentState state = new(new Tournament(5));
        IPairingService pairingService = new PairingService();
        return new MainViewModel(
            new TournamentExportService(notificationService),
            new PersistenceViewModel(fileService, new FakeFileDialogService(), state, notificationService, new CriteriaCalculator()),
            state,
            new InlineUiDispatcher(),
            pairingService,
            dialogService,
            notificationService,
            new TestEgdSelectionDialogService(),
            new TestEgdService(),
            new CriteriaCalculator());
    }

    private static MainViewModel CreateTestMainViewModel(
        ITournamentFileService fileService,
        ITournamentState state)
    {
        TestNotificationService notificationService = new();
        return CreateTestMainViewModel(
            new TournamentExportService(notificationService), fileService, state);
    }

    private static MainViewModel CreateTestMainViewModel(
        ITournamentExportService exportService,
        ITournamentFileService fileService,
        ITournamentState state)
    {
        TestDialogService dialogService = new();
        TestNotificationService notificationService = new();
        IPairingService pairingService = new PairingService();
        return new MainViewModel(
            exportService,
            new PersistenceViewModel(fileService, new FakeFileDialogService(), state, notificationService, new CriteriaCalculator()),
            state,
            new InlineUiDispatcher(),
            pairingService,
            dialogService,
            notificationService,
            new TestEgdSelectionDialogService(),
            new TestEgdService(),
            new CriteriaCalculator());
    }

    [Fact]
    public void Constructor_PersistenceWithDifferentState_Throws()
    {
        TestDialogService dialogService = new();
        TestNotificationService notificationService = new();
        TournamentState state = new(new Tournament(5));
        PersistenceViewModel otherPersistence = new(
            new FakeTournamentFileService(), new FakeFileDialogService(),
            new TournamentState(new Tournament(5)), notificationService, new CriteriaCalculator());

        ArgumentException ex = Assert.Throws<ArgumentException>(() => new MainViewModel(
            new TournamentExportService(notificationService),
            otherPersistence,
            state,
            new InlineUiDispatcher(),
            new PairingService(),
            dialogService,
            notificationService,
            new TestEgdSelectionDialogService(),
            new TestEgdService(),
            new CriteriaCalculator()));
        Assert.Equal("persistenceViewModel", ex.ParamName);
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
    public async Task CreateNewTournament_RaisesTournamentReplacedEvent()
    {
        MainViewModel viewModel = CreateTestMainViewModel(new FakeTournamentFileService(), confirm: (_, _) => true);
        List<TournamentStateChangedEventArgs> received = [];
        viewModel.TournamentState.TournamentStateChanged += (_, e) => received.Add(e);
        Tournament original = viewModel.Tournament;

        await viewModel.Persistence.CreateNewTournamentCommand.ExecuteAsync(null);

        TournamentStateChangedEventArgs change = Assert.Single(received);
        Assert.Equal(TournamentChangeType.TournamentReplaced, change.Changes);
        Assert.NotSame(original, change.Tournament);
        Assert.Same(viewModel.Tournament, change.Tournament);
    }
}