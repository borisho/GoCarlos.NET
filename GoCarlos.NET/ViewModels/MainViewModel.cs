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
using GoCarlos.NET.Events;
using GoCarlos.NET.Export;
using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Models.Records;
using GoCarlos.NET.Pairings;
using GoCarlos.NET.Services;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;

namespace GoCarlos.NET.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly ObservableCollection<PlayerViewModel> playerViewModel;
    private readonly ObservableCollection<PairingViewModel> pairingViewModel;
    private readonly ObservableCollection<PlayerViewModel> unpairedPlayers;
    private readonly ITournamentFileService tournamentFileService;
    private readonly Action<string> showPersistenceError;
    private readonly Action<string> showPairingError;
    private readonly SemaphoreSlim tournamentSaveSemaphore = new(1, 1);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedPairing), nameof(SelectedPairingIsBye))]
    public partial PairingViewModel? SelectedPairing { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSuitableToDelete))]
    public partial PlayerViewModel? SelectedPlayer { get; set; }

    private Tournament tournament;

    public MainViewModel(ITournamentFileService tournamentFileService)
        : this(tournamentFileService, ShowPersistenceError, ShowPairingError)
    {
    }

    internal MainViewModel(ITournamentFileService tournamentFileService, Action<string> showPersistenceError)
        : this(tournamentFileService, showPersistenceError, ShowPairingError)
    {
    }

    internal MainViewModel(
        ITournamentFileService tournamentFileService,
        Action<string> showPersistenceError,
        Action<string> showPairingError)
    {
        this.tournamentFileService = tournamentFileService;
        this.showPersistenceError = showPersistenceError;
        this.showPairingError = showPairingError;

        SetTournament(new(5));

        playerViewModel = [];
        PlayerData = CollectionViewSource.GetDefaultView(playerViewModel);
        PlayerData.SortDescriptions.Add(new SortDescription(nameof(PlayerViewModel.Place), ListSortDirection.Ascending));

        pairingViewModel = [];
        PairingData = CollectionViewSource.GetDefaultView(pairingViewModel);
        PairingData.SortDescriptions.Add(new SortDescription(nameof(PairingViewModel.Board), ListSortDirection.Ascending));

        unpairedPlayers = [];
        UnpairedPlayers = CollectionViewSource.GetDefaultView(unpairedPlayers);
        UnpairedPlayers.SortDescriptions.Add(new SortDescription(nameof(PlayerViewModel.Score), ListSortDirection.Descending));
        UnpairedPlayers.SortDescriptions.Add(new SortDescription(nameof(PlayerViewModel.Gor), ListSortDirection.Descending));
    }

    public ICollectionView PlayerData { get; }
    public ICollectionView PairingData { get; }
    public ICollectionView UnpairedPlayers { get; }

    public bool HasSelectedPairing { get => SelectedPairing is not null; }
    public Visibility SelectedPairingIsBye
    {
        get
        {
            if (SelectedPairing is not null)
            {
                if (SelectedPairing.Pairing.White.Group == Group.Bye)
                {
                    return Visibility.Collapsed;
                }

                else
                {
                    return Visibility.Visible;
                }
            }

            return Visibility.Collapsed;
        }
    }
    public Visibility IsSuitableToDelete => SelectedPlayer is not null
        && SelectedPlayer.Player.Pairings.Count > 0
        ? Visibility.Collapsed : Visibility.Visible;

    public Tournament Tournament { get => tournament; }

    public bool IsCurrentRoundCounting
    {
        get => tournament.CountCurrentRound;
        set
        {
            tournament.CountCurrentRound = value;
            GoToAndRefreshRound(CurrentRoundNumber);
        }
    }
    public bool CanGoNextRound { get => tournament.CurrentRound < tournament.NumberOfRounds - 1; }
    public bool CanGoPreviousRound { get => tournament.CurrentRound > 0; }
    public sbyte CurrentRoundNumber
    {
        get => tournament.CurrentRound;
        set => GoToAndRefreshRound(value);
    }
    public string GetTitle { get => "GoCarlos " + Utils.VERSION + " - Kolo " + (tournament.CurrentRound + 1).ToString(); }

    #region GoToRound visibility

    public Visibility GTR1V { get => tournament.NumberOfRounds > 0 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility GTR2V { get => tournament.NumberOfRounds > 1 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility GTR3V { get => tournament.NumberOfRounds > 2 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility GTR4V { get => tournament.NumberOfRounds > 3 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility GTR5V { get => tournament.NumberOfRounds > 4 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility GTR6V { get => tournament.NumberOfRounds > 5 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility GTR7V { get => tournament.NumberOfRounds > 6 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility GTR8V { get => tournament.NumberOfRounds > 7 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility GTR9V { get => tournament.NumberOfRounds > 8 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility GTR10V { get => tournament.NumberOfRounds > 9 ? Visibility.Visible : Visibility.Collapsed; }

    #endregion

    #region Wallist round visibility

    public Visibility R2V { get => tournament.CurrentRound > 0 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility R3V { get => tournament.CurrentRound > 1 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility R4V { get => tournament.CurrentRound > 2 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility R5V { get => tournament.CurrentRound > 3 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility R6V { get => tournament.CurrentRound > 4 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility R7V { get => tournament.CurrentRound > 5 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility R8V { get => tournament.CurrentRound > 6 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility R9V { get => tournament.CurrentRound > 7 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility R10V { get => tournament.CurrentRound > 8 ? Visibility.Visible : Visibility.Collapsed; }
    public Visibility MM
    {
        get => tournament.CriteriaSettings.Criterias.Select(c => c.Type)
            .Contains(CriteriaType.MMS) ? Visibility.Visible : Visibility.Collapsed;
    }
    public Visibility SOS
    {
        get => tournament.CriteriaSettings.Criterias.Select(c => c.Type)
            .Contains(CriteriaType.SOS) ? Visibility.Visible : Visibility.Collapsed;
    }
    public Visibility SOSOS
    {
        get => tournament.CriteriaSettings.Criterias.Select(c => c.Type)
            .Contains(CriteriaType.SSS) ? Visibility.Visible : Visibility.Collapsed;
    }
    public Visibility SODOS
    {
        get => tournament.CriteriaSettings.Criterias.Select(c => c.Type)
            .Contains(CriteriaType.SDS) ? Visibility.Visible : Visibility.Collapsed;
    }

    #endregion

    [RelayCommand]
    private void CreateNewTournament()
    {
        if (MessageBox.Show("Vytvoriť nový turnaj? Neuložené zmeny budú stratené!",
            "Vytvoriť nový turnaj",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning) == MessageBoxResult.Yes)
        {
            ClearObservables();
            SetTournament(new(5));
            GoToAndRefreshRound(0);
        }
    }

    [RelayCommand]
    private void LoadTournament()
    {
        LoadedTournamentState loadedState;
        try
        {
            Tournament? loadedTournament = tournamentFileService.LoadTournament();
            if (loadedTournament is null) return;

            loadedState = PrepareLoadedTournament(loadedTournament);
        }
        catch (Exception ex)
        {
            showPersistenceError("Nepodarilo sa načítať turnaj zo súboru!\n\n" + ex.Message);
            return;
        }

        CommitLoadedTournament(loadedState);
    }

    private LoadedTournamentState PrepareLoadedTournament(Tournament loadedTournament)
    {

        sbyte criteriaRound = loadedTournament.CountCurrentRound
            ? (sbyte)(loadedTournament.CurrentRound + 1)
            : loadedTournament.CurrentRound;
        loadedTournament.CalculateCriteria(criteriaRound);

        Round currentRound = loadedTournament.Rounds[loadedTournament.CurrentRound];
        List<PlayerViewModel> loadedPlayers = [.. loadedTournament.Players
            .Select(player => new PlayerViewModel(loadedTournament, player))];
        List<PairingViewModel> loadedPairings = [.. currentRound.Pairings
            .Select(pairing => new PairingViewModel(pairing))];
        List<PlayerViewModel> loadedUnpairedPlayers = [.. currentRound.UnpairedPlayers
            .Select(player => new PlayerViewModel(loadedTournament, player))];

        foreach (PairingViewModel pairing in loadedPairings)
        {
            pairing.DeletePairingRequested += OnSelectedPairingDelete;
        }

        return new(loadedTournament, loadedPlayers, loadedPairings, loadedUnpairedPlayers);
    }

    private void CommitLoadedTournament(LoadedTournamentState loadedState)
    {
        SelectedPlayer = null;
        SelectedPairing = null;
        ClearObservables();
        SetTournament(loadedState.Tournament);

        foreach (PlayerViewModel player in loadedState.Players)
        {
            playerViewModel.Add(player);
        }

        foreach (PairingViewModel pairing in loadedState.Pairings)
        {
            pairingViewModel.Add(pairing);
        }

        foreach (PlayerViewModel player in loadedState.UnpairedPlayers)
        {
            unpairedPlayers.Add(player);
        }

        CallPropertyChangedEvent();
    }

    private sealed record LoadedTournamentState(
        Tournament Tournament,
        List<PlayerViewModel> Players,
        List<PairingViewModel> Pairings,
        List<PlayerViewModel> UnpairedPlayers);

    private static void ShowPersistenceError(string message) => MessageBox.Show(message,
        "Chyba!",
        MessageBoxButton.OK,
        MessageBoxImage.Error);

    private static void ShowPairingError(string message) => MessageBox.Show(message,
        "Chyba párovania",
        MessageBoxButton.OK,
        MessageBoxImage.Error);

    private void HandlePairingError(Exception exception)
    {
        Trace.TraceError("Pairing generation failed: {0}", exception);
        showPairingError("Pri vytváraní párovania nastala neočakávaná chyba.\n\n" + exception.Message);
    }

    public async Task WaitForActiveTournamentSaveAsync()
    {
        await tournamentSaveSemaphore.WaitAsync();
        tournamentSaveSemaphore.Release();
    }

    [RelayCommand]
    private async Task SaveTournamentAsync()
    {
        if (!await tournamentSaveSemaphore.WaitAsync(0)) return;

        try
        {
            await tournamentFileService.SaveTournamentAsync(tournament);
        }
        catch (OperationCanceledException)
        {
            showPersistenceError("Nepodarilo sa uložiť turnaj do súboru: operácia trvala dlhšie ako 30 sekúnd.");
        }
        catch (Exception ex)
        {
            showPersistenceError("Nepodarilo sa uložiť turnaj do súboru!\n\n" + ex.Message);
        }
        finally
        {
            tournamentSaveSemaphore.Release();
        }
    }

    [RelayCommand]
    private void AddPlayerWindow(bool? param)
    {
        bool addOneMore = param ?? false;

        PlayerWindowViewModel pwvm = new(null, tournament.NumberOfRounds, addOneMore);
        pwvm.AddPlayerEvent += OnAddPlayer;

        PlayerWindow playerWindow = new()
        {
            Title = "Pridať hráča",
            DataContext = pwvm,
        };

        playerWindow.Show();
    }
    private void OnAddPlayer(object? sender, PlayerEventArgs args)
    {
        AddPlayer(args.Player);
        GoToAndRefreshRound(CurrentRoundNumber);

        bool param = args.Bool ?? false;

        if (param)
        {
            AddPlayerWindowCommand.Execute(param);
        }
    }

    private void AddPlayer(Player player)
    {
        foreach (sbyte i in player.RoundsPlaying)
        {
            tournament.Rounds[i].AddPlayer(player);
        }

        tournament.Players.Add(player);
        playerViewModel.Add(new(tournament, player));
    }

    private void AddPlayerBatch(List<Player> players)
    {
        foreach (Player player in players)
        {
            AddPlayer(player);
        }
    }

    [RelayCommand]
    private void GoToSettigns()
    {
        SettingsWindow settingsWindow = new()
        {
            DataContext = new SettingsViewModel(this)
        };
        settingsWindow.ShowDialog();
    }

    [RelayCommand]
    private void MakeMsrPairings()
    {
        List<Player> players = [.. Utils.GetOrderedPlayerList(tournament.CriteriaSettings,
            [.. unpairedPlayers.Select(pvm => pvm.Player)], tournament.CountCurrentRound)];

        // Add BYE player if ODD number of Players
        if (players.Count % 2 == 1) players.Add(tournament.ByePlayer);

        List<(PlayerWrapper P1, PlayerWrapper P2)>? pairings;
        try
        {
            pairings = MsrGenerator.Pair(players);
        }
        catch (Exception ex)
        {
            HandlePairingError(ex);
            return;
        }

        if (pairings is null)
        {
            showPairingError("Nepodarilo sa vytvoriť párovanie pre zadaných hráčov!");
            return;
        }

        if (pairings.Count == 0) return;

        Round currentRound = tournament.Rounds[tournament.CurrentRound];
        foreach ((PlayerWrapper P1, PlayerWrapper P2) in pairings)
        {
            Pairing? _ = currentRound.AddPairing(P1.Player, P2.Player, 9, true, true);
        }

        tournament.ResetBoardNumbers();

        GoToAndRefreshRound(CurrentRoundNumber);
    }

    [RelayCommand]
    private void MakePairings()
    {
        MakePairings([.. unpairedPlayers.Select(pvm => pvm.Player)]);
    }

    [RelayCommand]
    private void DropPairings()
    {
        Round round = tournament.Rounds[tournament.CurrentRound];
        foreach (Pairing p in round.Pairings.ToList())
        {
            round.RemovePairing(p);
        }

        GoToAndRefreshRound(CurrentRoundNumber);
    }

    [RelayCommand]
    private void MakePairingSelection(object? obj)
    {
        if (obj is not null)
        {
            System.Collections.IList list = (System.Collections.IList)obj;
            MakePairings([.. list.Cast<PlayerViewModel>().Select(pvm => pvm.Player)]);
        }
    }

    private void MakePairings(List<Player> playersToPair)
    {
        Round currentRound = tournament.Rounds[tournament.CurrentRound];

        PairParameters parameters = new(currentRound,
            tournament.AvoidSameCityPairing,
            tournament.HandicapReduction,
            tournament.HandicapBasedMm,
            tournament.HandicapMaxNine,
            tournament.TopGroupPairingMethod,
            tournament.PairingMethod,
            tournament.AdditionMethod
        );

        List<Player> players = [.. Utils.GetOrderedPlayerList(tournament.CriteriaSettings, playersToPair, tournament.CountCurrentRound)];

        // Add BYE player if ODD number of Players
        if (players.Count % 2 == 1) players.Add(tournament.ByePlayer);

        PairingGenerationResult result;
        try
        {
            result = Generator.Pair(parameters, players);
        }
        catch (Exception ex)
        {
            HandlePairingError(ex);
            return;
        }

        if (result.Status == PairingGenerationStatus.NoValidPairing)
        {
            showPairingError("Nepodarilo sa vytvoriť párovanie pre zadaných hráčov!");
            return;
        }

        if (result.Status == PairingGenerationStatus.Cancelled) return;

        IReadOnlyList<(PlayerWrapper P1, PlayerWrapper P2)> pairings = result.Pairings;
        if (pairings.Count == 0) return;

        foreach ((PlayerWrapper P1, PlayerWrapper P2) in pairings)
        {
            Pairing? _ = currentRound.AddPairing(P1.Player, P2.Player,
                tournament.HandicapReduction,
                tournament.HandicapBasedMm,
                tournament.HandicapMaxNine);
        }

        tournament.ResetBoardNumbers();

        GoToAndRefreshRound(CurrentRoundNumber);
    }

    [RelayCommand]
    private void EditSelectedPlayer()
    {
        if (SelectedPlayer is not null)
        {
            PlayerWindowViewModel pwvm = new(SelectedPlayer, tournament.NumberOfRounds, false);
            pwvm.EditPlayerEvent += OnEditPlayer;

            PlayerWindow playerWindow = new()
            {
                Title = SelectedPlayer.FullName,
                DataContext = pwvm,
            };
            playerWindow.ShowDialog();

            pwvm.EditPlayerEvent -= OnEditPlayer;
        }
    }

    [RelayCommand]
    private void DeleteSelectedPlayer()
    {
        if (SelectedPlayer is not null)
        {
            PlayerViewModel pvm = SelectedPlayer;

            foreach (Round r in tournament.Rounds)
            {
                r.RemovePlayer(SelectedPlayer.Player);
            }

            unpairedPlayers.Remove(pvm);
            playerViewModel.Remove(pvm);
            tournament.Players.Remove(pvm.Player);

            GoToAndRefreshRound(CurrentRoundNumber);
        }
    }

    private void OnEditPlayer(object? sender, PlayerEventArgs args)
    {
        tournament.UpdatePlayerPlayingRounds(args.Player);
        GoToAndRefreshRound(CurrentRoundNumber);
    }
    public void SelectedPairingClose(object? sender, EventArgs args)
    {
        GoToAndRefreshRound(CurrentRoundNumber);
    }
    private void OnSelectedPairingDelete(object? sender, EventArgs args)
    {
        if (sender is PairingViewModel pairing)
        {
            DeletePairingViewModel(pairing);
        }
    }

    [RelayCommand]
    private void EditSelectedPairing()
    {
        if (SelectedPairing is not null)
        {
            PairingWindow pairingWindow = new()
            {
                DataContext = SelectedPairing
            };
            pairingWindow.Closed += SelectedPairingClose;
            pairingWindow.ShowDialog();
        }
    }

    [RelayCommand]
    private void SwapColors()
    {
        SelectedPairing?.SwapColorsCommand.Execute(null);
        GoToAndRefreshRound(CurrentRoundNumber);
    }

    [RelayCommand]
    private void EditPairingResult()
    {
        if (SelectedPairing is not null && SelectedPairing.Pairing.White.Group != Group.Bye)
        {
            Group whitePlayerGroup = SelectedPairing.Pairing.White.Group;
            if (whitePlayerGroup != Group.Bye)
            {
                SelectedPairing.SetResult(Utils.Next(SelectedPairing.Pairing.Result));
                GoToAndRefreshRound(CurrentRoundNumber);
            }
        }
    }

    [RelayCommand]
    private void EditPlayerGroup()
    {
        if (SelectedPlayer is not null && SelectedPlayer.Player.Group != Group.Bye)
        {
            Group newGroup = Utils.Next(SelectedPlayer.GroupColor);
            SelectedPlayer.GroupColor = newGroup == Group.Bye ? Utils.Next(newGroup) : newGroup;
            GoToAndRefreshRound(CurrentRoundNumber);
        }
    }

    [RelayCommand]
    private void DeleteSelectedPairing()
    {
        if (SelectedPairing is not null)
        {
            DeletePairingViewModel(SelectedPairing);
        }
    }

    private void DeletePairingViewModel(PairingViewModel pairing)
    {
        int pairingIndex = -1;
        for (int i = 0; i < pairingViewModel.Count; i++)
        {
            if (ReferenceEquals(pairingViewModel[i], pairing))
            {
                pairingIndex = i;
                break;
            }
        }

        if (pairingIndex < 0 || !DeletePairing(pairing.Pairing)) return;

        pairing.DeletePairingRequested -= OnSelectedPairingDelete;
        pairingViewModel.RemoveAt(pairingIndex);
        GoToAndRefreshRound(CurrentRoundNumber);
    }

    private bool DeletePairing(Pairing pairing)
    {
        (bool B, _) = tournament.Rounds[tournament.CurrentRound].RemovePairing(pairing);

        if (B)
        {
            unpairedPlayers.Add(new(tournament, pairing.Black));

            if (pairing.White.Group != Group.Bye)
            {
                unpairedPlayers.Add(new(tournament, pairing.White));
            }

            tournament.ResetBoardNumbers();

            return true;
        }

        return false;
    }

    [RelayCommand]
    private void ExportWallist()
    {
        if (playerViewModel.Count == 0)
        {
            MessageBox.Show("Prázdny wallist!", "Výpis", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        SaveFileDialog sfd = new()
        {
            Title = "Exportovať do",
            DefaultExt = ".txt",
            Filter = "Text documents (.txt)|*.txt"
        };

        if (sfd.ShowDialog() == true)
        {
            using Stream myStream = sfd.OpenFile();
            using StreamWriter writer = new(myStream);
            TournamentExportWriter.WriteWallist(writer, tournament, PlayerData.Cast<PlayerViewModel>());
        }
    }

    [RelayCommand]
    private void ExportPairing()
    {
        if (pairingViewModel.Count == 0)
        {
            MessageBox.Show("Prázdne párovanie!", "Výpis", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        SaveFileDialog sfd = new()
        {
            Title = "Exportovať do",
            DefaultExt = ".txt",
            Filter = "Text documents (.txt)|*.txt"
        };

        if (sfd.ShowDialog() == true)
        {
            using Stream myStream = sfd.OpenFile();
            using StreamWriter writer = new(myStream);
            TournamentExportWriter.WritePairings(writer, tournament, PairingData.Cast<PairingViewModel>());
        }
    }

    [RelayCommand]
    private void ExportEgd()
    {
        if (playerViewModel.Count == 0)
        {
            MessageBox.Show("Prázdny wallist!", "Výpis", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        SaveFileDialog sfd = new()
        {
            Title = "Exportovať do",
            DefaultExt = ".txt",
            Filter = "Text documents (.txt)|*.txt"
        };

        if (sfd.ShowDialog() == true)
        {
            using Stream myStream = sfd.OpenFile();
            using StreamWriter writer = new(myStream);
            TournamentExportWriter.WriteEgd(writer, tournament, PlayerData.Cast<PlayerViewModel>());
        }
    }

    [RelayCommand]
    private void GeneratePlayers(int number)
    {
        List<string> clubs =
        [
            "Kosi",
            "Brat",
            "Vlky",
            "Brno",
            "Prah",

            "Pres",
            "Rozn",
            "SoIm",
            "ProG",
            "kVag",
        ];
        List<string> countryCode =
        [
            "SK",
            "CZ",
            "DE",
            "HU",
            "PL",

            "RS",
            "UA",
            "RU",
            "RO",
            "BG",
        ];

        List<Player> players = [];

        for (int i = 0; i < number; i++)
        {
            EGD_Data data = new()
            {
                Club = clubs[Utils.Random.Next(10)],
                Country_Code = countryCode[Utils.Random.Next(10)],
                Name = Utils.Random.NextInt64(100000, 1000000).ToString(),
                Last_Name = Utils.Random.NextInt64(100000, 1000000).ToString(),
                Grade = Utils.GetGrade(Utils.Random.Next(38))
            };

            players.Add(new(data, tournament.NumberOfRounds));
        }

        AddPlayerBatch(players);
        GoToAndRefreshRound(CurrentRoundNumber);
    }

    [RelayCommand]
    private void IncreaseRound() { GoToAndRefreshRound((sbyte)(CurrentRoundNumber + 1)); }

    [RelayCommand]
    private void DecreaseRound() { GoToAndRefreshRound((sbyte)(CurrentRoundNumber - 1)); }

    [RelayCommand]
    public void GoToAndRefreshRound(sbyte round)
    {
        if (round < 0 || round >= tournament.NumberOfRounds || round >= tournament.Rounds.Count)
        {
            Debug.WriteLine($"Ignoring invalid round number {round}.");
            return;
        }

        tournament.CurrentRound = round;
        CalculateCriteria();

        foreach (PlayerViewModel pvm in playerViewModel)
        {
            pvm.CurrentRound = CurrentRoundNumber;
        }

        ClearAndFillPairings(tournament.Rounds[CurrentRoundNumber]);

        PlayerData.Refresh();
        PairingData.Refresh();
        UnpairedPlayers.Refresh();

        CallPropertyChangedEvent();
    }

    [RelayCommand]
    private void CountCurrentRound()
    {
        IsCurrentRoundCounting = !IsCurrentRoundCounting;
    }

    [RelayCommand]
    private static void Exit()
    {
        if (MessageBox.Show("Ukončiť program? Neuložené zmeny budú navždy stratené!",
            "Ukončiť program",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning) == MessageBoxResult.Yes)
        {
            Application.Current.MainWindow?.Close();
        }
    }

    private void ClearPairingViewModels()
    {
        foreach (PairingViewModel pairing in pairingViewModel)
        {
            pairing.DeletePairingRequested -= OnSelectedPairingDelete;
        }

        pairingViewModel.Clear();
    }

    private void ClearObservables()
    {
        playerViewModel.Clear();
        ClearPairingViewModels();
        unpairedPlayers.Clear();
    }

    private void ClearAndFillPairings(Round round)
    {
        ClearPairingViewModels();
        unpairedPlayers.Clear();

        foreach (Pairing p in round.Pairings)
        {
            PairingViewModel pvm = new(p);

            pvm.DeletePairingRequested += OnSelectedPairingDelete;

            pairingViewModel.Add(pvm);
        }

        foreach (Player p in round.UnpairedPlayers)
        {
            unpairedPlayers.Add(new(tournament, p));
        }
    }

    private void CalculateCriteria()
    {
        if (tournament.CountCurrentRound)
        {
            tournament.CalculateCriteria((sbyte)(CurrentRoundNumber + 1));
        }
        else
        {
            tournament.CalculateCriteria(CurrentRoundNumber);
        }
    }

    private void CallPropertyChangedEvent()
    {
        OnPropertyChanged(nameof(CurrentRoundNumber));
        OnPropertyChanged(nameof(IsCurrentRoundCounting));
        OnPropertyChanged(nameof(CanGoNextRound));
        OnPropertyChanged(nameof(CanGoPreviousRound));
        OnPropertyChanged(nameof(GetTitle));
        OnPropertyChanged(nameof(GTR1V));
        OnPropertyChanged(nameof(GTR2V));
        OnPropertyChanged(nameof(GTR3V));
        OnPropertyChanged(nameof(GTR4V));
        OnPropertyChanged(nameof(GTR5V));
        OnPropertyChanged(nameof(GTR6V));
        OnPropertyChanged(nameof(GTR7V));
        OnPropertyChanged(nameof(GTR8V));
        OnPropertyChanged(nameof(GTR9V));
        OnPropertyChanged(nameof(GTR10V));
        OnPropertyChanged(nameof(R2V));
        OnPropertyChanged(nameof(R3V));
        OnPropertyChanged(nameof(R4V));
        OnPropertyChanged(nameof(R5V));
        OnPropertyChanged(nameof(R6V));
        OnPropertyChanged(nameof(R7V));
        OnPropertyChanged(nameof(R8V));
        OnPropertyChanged(nameof(R9V));
        OnPropertyChanged(nameof(R10V));
        OnPropertyChanged(nameof(IsSuitableToDelete));
        RaiseCriteriaVisibilityChanged();
    }

    private void OnCriteriasChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => RaiseCriteriaVisibilityChanged();

    private void RaiseCriteriaVisibilityChanged()
    {
        OnPropertyChanged(nameof(MM));
        OnPropertyChanged(nameof(SOS));
        OnPropertyChanged(nameof(SOSOS));
        OnPropertyChanged(nameof(SODOS));
    }

    [MemberNotNull(nameof(tournament))]
    private void SetTournament(Tournament newTournament)
    {
        tournament?.CriteriaSettings.Criterias.CollectionChanged -= OnCriteriasChanged;
        tournament = newTournament;
        tournament.CriteriaSettings.Criterias.CollectionChanged += OnCriteriasChanged;
        RaiseCriteriaVisibilityChanged();
    }
}
