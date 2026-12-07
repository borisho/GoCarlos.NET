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
using GoCarlos.NET.Export;
using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Models.Records;
using GoCarlos.NET.Pairings;
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.Services.Impl;
using Microsoft.Win32;
using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;

namespace GoCarlos.NET.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly ObservableCollection<PlayerViewModel> _playerViewModel;
    private readonly ObservableCollection<PairingViewModel> _pairingViewModel;
    private readonly ObservableCollection<PlayerViewModel> _unpairedPlayers;
    private readonly ITournamentFileService _tournamentFileService;
    private readonly ITournamentState _tournamentState;

    private readonly Action<string> _showPersistenceError;
    private readonly Action<string> _showPairingError;

    private readonly SemaphoreSlim _persistenceSemaphore = new(1, 1);
    private readonly Lock _activePersistenceLock = new();
    private TaskCompletionSource? _activePersistenceCompletion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedPairing), nameof(SelectedPairingIsBye))]
    public partial PairingViewModel? SelectedPairing { get; set; }

    partial void OnSelectedPairingChanged(PairingViewModel? value)
    {
        EditPairingResultCommand.NotifyCanExecuteChanged();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSuitableToDelete))]
    [NotifyCanExecuteChangedFor(nameof(EditSelectedPlayerCommand), nameof(DeleteSelectedPlayerCommand))]
    public partial PlayerViewModel? SelectedPlayer { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BarVisibility))]
    public partial bool IsPersistenceOperationInProgress { get; set; }

    [ObservableProperty]
    public partial int PersistenceProgress { get; set; }

    [ObservableProperty]
    public partial string PersistenceStatus { get; set; } = string.Empty;

    public Visibility BarVisibility => IsPersistenceOperationInProgress ? Visibility.Visible : Visibility.Collapsed;

    public MainViewModel(ITournamentFileService tournamentFileService) : this(tournamentFileService,
        new TournamentState(new(5)), ShowPersistenceError, ShowPairingError)
    {
    }

    public MainViewModel(ITournamentFileService tournamentFileService, ITournamentState tournamentState)
        : this(tournamentFileService, tournamentState, ShowPersistenceError, ShowPairingError)
    {
    }

    internal MainViewModel(ITournamentFileService tournamentFileService, Action<string> showPersistenceError)
        : this(tournamentFileService, new TournamentState(new(5)), showPersistenceError, ShowPairingError)
    {
    }

    internal MainViewModel(
        ITournamentFileService tournamentFileService,
        Action<string> showPersistenceError,
        Action<string> showPairingError)
        : this(tournamentFileService, new TournamentState(new(5)), showPersistenceError, showPairingError)
    {
    }

    internal MainViewModel(
        ITournamentFileService tournamentFileService,
        ITournamentState tournamentState,
        Action<string> showPersistenceError,
        Action<string> showPairingError)
    {
        ArgumentNullException.ThrowIfNull(tournamentFileService);
        ArgumentNullException.ThrowIfNull(tournamentState);

        _tournamentFileService = tournamentFileService;
        _tournamentState = tournamentState;
        _tournamentState.TournamentChanged += OnTournamentChanged;
        _showPersistenceError = showPersistenceError;
        _showPairingError = showPairingError;

        SetTournament(_tournamentState.Tournament);

        _playerViewModel = [];
        PlayerData = CollectionViewSource.GetDefaultView(_playerViewModel);
        PlayerData.SortDescriptions.Add(new SortDescription(nameof(PlayerViewModel.Place), ListSortDirection.Ascending));

        _pairingViewModel = [];
        PairingData = CollectionViewSource.GetDefaultView(_pairingViewModel);
        PairingData.SortDescriptions.Add(new SortDescription(nameof(PairingViewModel.Board), ListSortDirection.Ascending));

        _unpairedPlayers = [];
        UnpairedPlayers = CollectionViewSource.GetDefaultView(_unpairedPlayers);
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
    public Visibility IsSuitableToDelete => SelectedPlayer is null || CanDeleteSelectedPlayer()
        ? Visibility.Visible : Visibility.Collapsed;
    public Tournament Tournament => _tournamentState.Tournament;
    public ITournamentState TournamentState => _tournamentState;
    public bool IsCurrentRoundCounting
    {
        get => Tournament.CountCurrentRound;
        set
        {
            Tournament.CountCurrentRound = value;
            RefreshCurrentRound();
        }
    }
    public bool CanGoNextRound { get => Tournament.CurrentRound < Tournament.NumberOfRounds - 1; }
    public bool CanGoPreviousRound { get => Tournament.CurrentRound > 0; }
    public sbyte CurrentRoundNumber
    {
        get => Tournament.CurrentRound;
        set => GoToAndRefreshRound(value);
    }
    public string Title { get => "GoCarlos " + Utils.VERSION + " - Kolo " + (Tournament.CurrentRound + 1).ToString(); }

    private IReadOnlyList<RoundMenuItem> _roundMenuItems = [];

    public IReadOnlyList<RoundMenuItem> RoundMenuItems
    {
        get
        {
            if (_roundMenuItems.Count != Tournament.NumberOfRounds)
            {
                _roundMenuItems = [.. Enumerable.Range(0, Tournament.NumberOfRounds)
                    .Select(i => new RoundMenuItem((sbyte)i, GoToAndRefreshRoundCommand))];
            }
            return _roundMenuItems;
        }
    }

    public int DisplayedRoundCount => Tournament.CurrentRound + 1;

    public Visibility MM => CriteriaVisibility(CriteriaType.MMS);
    public Visibility SOS => CriteriaVisibility(CriteriaType.SOS);
    public Visibility SOSOS => CriteriaVisibility(CriteriaType.SSS);
    public Visibility SODOS => CriteriaVisibility(CriteriaType.SDS);

    private Visibility CriteriaVisibility(CriteriaType type)
        => Tournament.CriteriaSettings.Criterias.Any(c => c.Type == type)
        ? Visibility.Visible
        : Visibility.Collapsed;

    [RelayCommand]
    private void CreateNewTournament()
    {
        if (MessageBox.Show("Vytvoriť nový turnaj? Neuložené zmeny budú stratené!",
            "Vytvoriť nový turnaj",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning) == MessageBoxResult.Yes)
        {
            StartNewTournament();
        }
    }

    internal void StartNewTournament()
    {
        ReplaceTournament(new(5));
        GoToAndRefreshRound(0);
    }

    private void ReplaceTournament(Tournament tournament)
    {
        SelectedPlayer = null;
        SelectedPairing = null;
        ClearObservables();
        SetTournament(tournament);
    }

    [RelayCommand]
    private async Task LoadTournamentAsync()
    {
        await RunPersistenceOperationAsync("Načítavam turnaj...", async () =>
        {
            Progress<int> progress = new(UpdatePersistenceProgress);

            try
            {
                Tournament? loadedTournament = await _tournamentFileService.LoadTournamentAsync(progress);
                if (loadedTournament is null) return;

                CommitLoadedTournament(loadedTournament);
            }
            catch (Exception ex)
            {
                _showPersistenceError("Nepodarilo sa načítať turnaj zo súboru!\n\n" + ex.Message);
            }
        });
    }

    private void CommitLoadedTournament(Tournament loadedTournament)
    {
        loadedTournament.CalculateCriteria(GetCriteriaRound(loadedTournament));
        ReplaceTournament(loadedTournament);

        foreach (Player player in Tournament.Players)
            _playerViewModel.Add(new(_tournamentState, player));

        Round currentRound = Tournament.Rounds[Tournament.CurrentRound];

        foreach (Pairing pairing in currentRound.Pairings)
        {
            PairingViewModel pairingViewModel = new(pairing);
            pairingViewModel.DeletePairingRequested += OnSelectedPairingDelete;
            _pairingViewModel.Add(pairingViewModel);
        }

        foreach (Player player in currentRound.UnpairedPlayers)
            _unpairedPlayers.Add(new(_tournamentState, player));

        CallPropertyChangedEvent();
    }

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
        _showPairingError("Pri vytváraní párovania nastala neočakávaná chyba.\n\n" + exception.Message);
    }

    [RelayCommand]
    private async Task SaveTournamentAsync()
    {
        await RunPersistenceOperationAsync("Ukladám turnaj...", async () =>
        {
            Progress<int> progress = new(UpdatePersistenceProgress);

            try
            {
                await _tournamentFileService.SaveTournamentAsync(Tournament, progress);
            }
            catch (OperationCanceledException)
            {
                _showPersistenceError("Nepodarilo sa uložiť turnaj do súboru: operácia trvala dlhšie ako 30 sekúnd.");
            }
            catch (JsonException ex)
            {
                _showPersistenceError("Nepodarilo sa pripraviť alebo serializovať turnaj!\n\n" + ex.Message);
            }
            catch (Exception ex)
            {
                _showPersistenceError("Nepodarilo sa uložiť turnaj do súboru!\n\n" + ex.Message);
            }
        });
    }

    [RelayCommand]
    private void AddPlayerWindow(bool? param)
    {
        bool addOneMore = param ?? false;

        PlayerWindowViewModel pwvm = new(null, Tournament.NumberOfRounds, addOneMore);
        pwvm.TryAddPlayer = player =>
        {
            AddPlayer(player);
            RefreshCurrentRound();

            if (pwvm.AddOneMore)
                AddPlayerWindowCommand.Execute(true);

            return true;
        };

        PlayerWindow playerWindow = new(pwvm)
        {
            Title = "Pridať hráča"
        };

        playerWindow.Show();
    }

    private void AddPlayer(Player player)
    {
        foreach (sbyte i in player.RoundsPlaying)
        {
            Tournament.Rounds[i].AddPlayer(player);
        }

        Tournament.Players.Add(player);
        _playerViewModel.Add(new(_tournamentState, player));
    }

    private void AddPlayerBatch(List<Player> players)
    {
        foreach (Player player in players)
        {
            AddPlayer(player);
        }
    }

    [RelayCommand]
    private void GoToSettings()
    {
        TournamentSettings initialSettings = TournamentSettings.FromTournament(Tournament);
        SettingsViewModel viewModel = new(initialSettings)
        {
            TryApplySettings = ApplyTournamentSettings
        };
        SettingsWindow settingsWindow = new(viewModel);
        settingsWindow.ShowDialog();
    }

    private bool ApplyTournamentSettings(TournamentSettings settings)
    {
        try
        {
            Tournament.ApplySettings(settings);
            RefreshCurrentRound();
            return true;
        }
        catch (Exception ex)
        {
            _showPersistenceError("Nepodarilo sa aplikovať nastavenia turnaja!\n\n" + ex.Message);
            return false;
        }
    }

    [RelayCommand]
    private void MakeMsrPairings()
    {
        List<Player> players = [.. Utils.GetOrderedPlayerList(Tournament.CriteriaSettings,
            [.. _unpairedPlayers.Select(pvm => pvm.Player)], Tournament.CountCurrentRound)];

        // Add BYE player if ODD number of Players
        if (players.Count % 2 == 1) players.Add(Tournament.ByePlayer);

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
            _showPairingError("Nepodarilo sa vytvoriť párovanie pre zadaných hráčov!");
            return;
        }

        if (pairings.Count == 0) return;

        Round currentRound = Tournament.Rounds[Tournament.CurrentRound];
        foreach ((PlayerWrapper P1, PlayerWrapper P2) in pairings)
        {
            Pairing? _ = currentRound.AddPairing(P1.Player, P2.Player, 9, true, true);
        }

        Tournament.ResetBoardNumbers();

        RefreshCurrentRound();
    }

    [RelayCommand]
    private void MakePairings()
    {
        MakePairings([.. _unpairedPlayers.Select(pvm => pvm.Player)]);
    }

    [RelayCommand]
    private void DropPairings()
    {
        Round round = Tournament.Rounds[Tournament.CurrentRound];
        foreach (Pairing p in round.Pairings.ToList())
        {
            round.RemovePairing(p);
        }

        RefreshCurrentRound();
    }

    [RelayCommand]
    private void MakePairingSelection(object? obj)
    {
        if (obj is IList list)
        {
            MakePairings([.. list.OfType<PlayerViewModel>().Select(pvm => pvm.Player)]);
        }
    }

    private void MakePairings(List<Player> playersToPair)
    {
        if (playersToPair.Count == 0) return;

        Round currentRound = Tournament.Rounds[Tournament.CurrentRound];

        PairParameters parameters = new(currentRound,
            Tournament.AvoidSameCityPairing,
            Tournament.HandicapReduction,
            Tournament.HandicapBasedMm,
            Tournament.HandicapMaxNine,
            Tournament.TopGroupPairingMethod,
            Tournament.PairingMethod,
            Tournament.AdditionMethod
        );

        List<Player> players = [.. Utils.GetOrderedPlayerList(Tournament.CriteriaSettings, playersToPair, Tournament.CountCurrentRound)];

        // Add BYE player if ODD number of Players
        if (players.Count % 2 == 1) players.Add(Tournament.ByePlayer);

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
            _showPairingError("Nepodarilo sa vytvoriť párovanie pre zadaných hráčov!");
            return;
        }

        if (result.Status == PairingGenerationStatus.Cancelled) return;

        IReadOnlyList<(PlayerWrapper P1, PlayerWrapper P2)> pairings = result.Pairings;
        if (pairings.Count == 0) return;

        foreach ((PlayerWrapper P1, PlayerWrapper P2) in pairings)
        {
            Pairing? _ = currentRound.AddPairing(P1.Player, P2.Player,
                Tournament.HandicapReduction,
                Tournament.HandicapBasedMm,
                Tournament.HandicapMaxNine);
        }

        Tournament.ResetBoardNumbers();

        RefreshCurrentRound();
    }

    [RelayCommand(CanExecute = nameof(CanEditSelectedPlayer))]
    private void EditSelectedPlayer()
    {
        if (!CanEditSelectedPlayer()) return;

        PlayerViewModel? selectedPlayer = SelectedPlayer;
        if (selectedPlayer is null) return;

        PlayerWindowViewModel pwvm = new(selectedPlayer, Tournament.NumberOfRounds, false)
        {
            TryEditPlayer = editedPlayer =>
            {
                selectedPlayer.ApplyEdit(editedPlayer);
                RefreshCurrentRound();
                return true;
            }
        };

        PlayerWindow playerWindow = new(pwvm)
        {
            Title = selectedPlayer.FullName
        };
        playerWindow.ShowDialog();

    }

    private bool CanEditSelectedPlayer() => SelectedPlayer is not null;


    [RelayCommand(CanExecute = nameof(CanDeleteSelectedPlayer))]
    private void DeleteSelectedPlayer()
    {
        if (!CanDeleteSelectedPlayer()) return;

        PlayerViewModel pvm = SelectedPlayer!;

        if (!Tournament.RemovePlayer(pvm.Player)) return;

        SelectedPlayer = null;
        _playerViewModel.Remove(pvm);

        RefreshCurrentRound();
    }

    private bool CanDeleteSelectedPlayer() => SelectedPlayer is not null && SelectedPlayer.Player.Pairings.Count == 0;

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
        if (SelectedPairing is null) return;

        PairingWindow pairingWindow = new()
        {
            DataContext = SelectedPairing
        };
        pairingWindow.ShowDialog();
        RefreshCurrentRound();
    }

    [RelayCommand]
    private void SwapColors()
    {
        SelectedPairing?.SwapColorsCommand.Execute(null);
        RefreshCurrentRound();
    }

    [RelayCommand(CanExecute = nameof(CanEditPairingResult))]
    private void EditPairingResult(PairingViewModel? pairing)
    {
        if (!CanEditPairingResult(pairing) || pairing is null) return;

        pairing.SetResult(Utils.Next(pairing.Pairing.Result));
        RefreshCurrentRound();
    }

    private static bool CanEditPairingResult(PairingViewModel? pairing)
    {
        return pairing is not null
            && pairing.Pairing.Black.Group != Group.Bye
            && pairing.Pairing.White.Group != Group.Bye;
    }

    [RelayCommand]
    private void EditPlayerGroup()
    {
        if (SelectedPlayer is not null && SelectedPlayer.Player.Group != Group.Bye)
        {
            Group newGroup = Utils.Next(SelectedPlayer.GroupColor);
            SelectedPlayer.GroupColor = newGroup == Group.Bye ? Utils.Next(newGroup) : newGroup;
            RefreshCurrentRound();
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
        (bool removed, _) = Tournament.Rounds[Tournament.CurrentRound].RemovePairing(pairing.Pairing);
        if (!removed) return;

        Tournament.ResetBoardNumbers();
        RefreshCurrentRound();
    }

    [RelayCommand]
    private void ExportWallist() => ExportToFile(_playerViewModel.Count == 0, "Prázdny wallist!",
        writer => TournamentExportWriter.WriteWallist(writer, Tournament, PlayerData.Cast<PlayerViewModel>()));

    [RelayCommand]
    private void ExportPairing() => ExportToFile(_pairingViewModel.Count == 0, "Prázdne párovanie!",
        writer => TournamentExportWriter.WritePairings(writer, Tournament, PairingData.Cast<PairingViewModel>()));

    [RelayCommand]
    private void ExportEgd() => ExportToFile(_playerViewModel.Count == 0, "Prázdny wallist!",
        writer => TournamentExportWriter.WriteEgd(writer, Tournament, PlayerData.Cast<PlayerViewModel>()));

    private static void ExportToFile(bool isEmpty, string emptyMessage, Action<StreamWriter> write)
    {
        if (isEmpty)
        {
            MessageBox.Show(emptyMessage, "Výpis", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        SaveFileDialog sfd = new()
        {
            Title = "Exportovať do",
            DefaultExt = ".txt",
            Filter = "Text documents (.txt)|*.txt"
        };

        if (sfd.ShowDialog() != true) return;

        using Stream myStream = sfd.OpenFile();
        using StreamWriter writer = new(myStream);
        write(writer);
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

            players.Add(new(data, Tournament.NumberOfRounds));
        }

        AddPlayerBatch(players);
        RefreshCurrentRound();
    }

    [RelayCommand(CanExecute = nameof(CanGoNextRound))]
    private void IncreaseRound() { GoToAndRefreshRound((sbyte)(CurrentRoundNumber + 1)); }

    [RelayCommand(CanExecute = nameof(CanGoPreviousRound))]
    private void DecreaseRound() { GoToAndRefreshRound((sbyte)(CurrentRoundNumber - 1)); }

    [RelayCommand]
    public void GoToAndRefreshRound(sbyte round)
    {
        if (round < 0 || round >= Tournament.NumberOfRounds || round >= Tournament.Rounds.Count)
        {
            Debug.WriteLine($"Ignoring invalid round number {round}.");
            return;
        }

        bool isSameRound = round == Tournament.CurrentRound;
        Pairing? selectedPairing = isSameRound ? SelectedPairing?.Pairing : null;
        Player? selectedPlayer = SelectedPlayer?.Player;

        Tournament.CurrentRound = round;
        CalculateCriteria();

        foreach (PlayerViewModel pvm in _playerViewModel)
        {
            pvm.CurrentRound = CurrentRoundNumber;
        }

        ClearAndFillPairings(Tournament.Rounds[CurrentRoundNumber]);
        // Refresh collection since Place is recalculateed
        PlayerData.Refresh();
        RestoreSelection(selectedPairing, selectedPlayer);
        CallPropertyChangedEvent();
    }

    private void RestoreSelection(Pairing? selectedPairing, Player? selectedPlayer)
    {
        PairingViewModel? newSelectedPairing = selectedPairing is null
            ? null
            : _pairingViewModel.FirstOrDefault(pvm => ReferenceEquals(pvm.Pairing, selectedPairing));

        if (!ReferenceEquals(SelectedPairing, newSelectedPairing))
        {
            SelectedPairing = null; // Needed to trigger PropertyChanged event
            SelectedPairing = newSelectedPairing;
        }

        PlayerViewModel? newSelectedPlayer = selectedPlayer is null
            ? null
            : _playerViewModel.FirstOrDefault(p => ReferenceEquals(p.Player, selectedPlayer));

        if (!ReferenceEquals(SelectedPlayer, newSelectedPlayer))
        {
            SelectedPlayer = null; // Needed to trigger PropertyChanged event
            SelectedPlayer = newSelectedPlayer;
        }
    }

    internal void RefreshCurrentRound()
    {
        sbyte lastRound = (sbyte)(Math.Min(Tournament.NumberOfRounds, Tournament.Rounds.Count) - 1);
        GoToAndRefreshRound(Math.Clamp(CurrentRoundNumber, (sbyte)0, lastRound));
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
        foreach (PairingViewModel pairing in _pairingViewModel)
        {
            pairing.DeletePairingRequested -= OnSelectedPairingDelete;
        }

        _pairingViewModel.Clear();
    }

    private void ClearObservables()
    {
        _playerViewModel.Clear();
        ClearPairingViewModels();
        _unpairedPlayers.Clear();
    }

    private void ClearAndFillPairings(Round round)
    {
        ClearPairingViewModels();
        _unpairedPlayers.Clear();

        foreach (Pairing p in round.Pairings)
        {
            PairingViewModel pvm = new(p);

            pvm.DeletePairingRequested += OnSelectedPairingDelete;

            _pairingViewModel.Add(pvm);
        }

        foreach (Player p in round.UnpairedPlayers)
        {
            _unpairedPlayers.Add(new(_tournamentState, p));
        }
    }

    private void CalculateCriteria() => Tournament.CalculateCriteria(GetCriteriaRound(Tournament));

    private static sbyte GetCriteriaRound(Tournament t) => t.CountCurrentRound
        ? (sbyte)(t.CurrentRound + 1) : t.CurrentRound;

    private void CallPropertyChangedEvent()
    {
        OnPropertyChanged(string.Empty);
        OnPropertyChanged(nameof(RoundMenuItems));
        OnPropertyChanged(nameof(DisplayedRoundCount));
        IncreaseRoundCommand.NotifyCanExecuteChanged();
        DecreaseRoundCommand.NotifyCanExecuteChanged();
        DeleteSelectedPlayerCommand.NotifyCanExecuteChanged();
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

    private void SetTournament(Tournament newTournament)
    {
        ArgumentNullException.ThrowIfNull(newTournament);

        if (!ReferenceEquals(_tournamentState.Tournament, newTournament))
        {
            _tournamentState.Replace(newTournament);
        }
        else
        {
            ConfigureTournament(_tournamentState.Tournament);
        }
    }

    private void OnTournamentChanged(object? sender, TournamentChangedEventArgs e)
        => ConfigureTournament(e.Previous, e.Current);

    private void ConfigureTournament(Tournament previous, Tournament? current = null)
    {
        Tournament t = current ?? previous;

        previous.CriteriaSettings.Criterias.CollectionChanged -= OnCriteriasChanged;
        t.CriteriaSettings.Criterias.CollectionChanged += OnCriteriasChanged;
        _roundMenuItems = [];
        OnPropertyChanged(nameof(RoundMenuItems));
        OnPropertyChanged(nameof(DisplayedRoundCount));
        RaiseCriteriaVisibilityChanged();
    }

    public Task WaitForActivePersistenceAsync()
    {
        lock (_activePersistenceLock)
        {
            return _activePersistenceCompletion?.Task ?? Task.CompletedTask;
        }
    }

    private async Task RunPersistenceOperationAsync(string status, Func<Task> operation)
    {
        if (!await _persistenceSemaphore.WaitAsync(0)) return;

        TaskCompletionSource completion;
        lock (_activePersistenceLock)
        {
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _activePersistenceCompletion = completion;
        }

        try
        {
            PersistenceProgress = 0;
            PersistenceStatus = status;
            IsPersistenceOperationInProgress = true;

            await operation();
        }
        finally
        {
            IsPersistenceOperationInProgress = false;
            PersistenceProgress = 100;
            PersistenceStatus = string.Empty;

            lock (_activePersistenceLock)
            {
                if (ReferenceEquals(_activePersistenceCompletion, completion))
                    _activePersistenceCompletion = null;

                completion.TrySetResult();
            }

            _persistenceSemaphore.Release();
        }
    }

    private void UpdatePersistenceProgress(int progress)
    {
        PersistenceProgress = Math.Clamp(progress, 0, 100);
    }
}
