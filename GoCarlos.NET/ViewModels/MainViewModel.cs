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
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.Services.Impl;
using GoCarlos.NET.Tests.ViewModels;
using Microsoft.Win32;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace GoCarlos.NET.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly PlayerListViewModel _playerListViewModel;
    private readonly PairingListViewModel _pairingListViewModel;
    private readonly RoundViewModel _roundViewModel;

    private readonly ITournamentFileService _tournamentFileService;
    private readonly ITournamentState _tournamentState;

    private readonly Action<string> _showPersistenceError;
    private readonly Action<string> _showPairingError;

    private readonly SemaphoreSlim _persistenceSemaphore = new(1, 1);
    private readonly Lock _activePersistenceLock = new();
    private TaskCompletionSource? _activePersistenceCompletion;

    public PairingViewModel? SelectedPairing
    {
        get => _pairingListViewModel?.SelectedPairing;
        set => _pairingListViewModel?.SelectedPairing = value;
    }

    public PlayerViewModel? SelectedPlayer
    {
        get => _playerListViewModel.SelectedPlayer;
        set => _playerListViewModel.SelectedPlayer = value;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BarVisibility))]
    public partial bool IsPersistenceOperationInProgress { get; set; }

    [ObservableProperty]
    public partial int PersistenceProgress { get; set; }

    [ObservableProperty]
    public partial string PersistenceStatus { get; set; } = string.Empty;

    public Visibility BarVisibility => IsPersistenceOperationInProgress ? Visibility.Visible : Visibility.Collapsed;

    public MainViewModel(ITournamentFileService tournamentFileService) : this(tournamentFileService,
        new TournamentState(new(5)), new PairingService(), ShowPersistenceError, ShowPairingError)
    {
    }

    public MainViewModel(ITournamentFileService tournamentFileService, ITournamentState tournamentState)
        : this(tournamentFileService, tournamentState, new PairingService(), ShowPersistenceError, ShowPairingError)
    {
    }

    internal MainViewModel(ITournamentFileService tournamentFileService, Action<string> showPersistenceError)
        : this(tournamentFileService, new TournamentState(new(5)), new PairingService(), showPersistenceError, ShowPairingError)
    {
    }

    internal MainViewModel(
        ITournamentFileService tournamentFileService,
        Action<string> showPersistenceError,
        Action<string> showPairingError)
        : this(tournamentFileService, new TournamentState(new(5)), new PairingService(), showPersistenceError, showPairingError)
    {
    }

    internal MainViewModel(
        ITournamentFileService tournamentFileService,
        ITournamentState tournamentState,
        IPairingService pairingService,
        Action<string> showPersistenceError,
        Action<string> showPairingError)
    {
        ArgumentNullException.ThrowIfNull(tournamentFileService);
        ArgumentNullException.ThrowIfNull(tournamentState);
        ArgumentNullException.ThrowIfNull(pairingService);

        _tournamentFileService = tournamentFileService;
        _tournamentState = tournamentState;
        _tournamentState.TournamentChanged += OnTournamentChanged;

        _showPersistenceError = showPersistenceError;
        _showPairingError = showPairingError;

        SetTournament(_tournamentState.Tournament);

        _playerListViewModel = new PlayerListViewModel(_tournamentState, RefreshCurrentRound);
        _playerListViewModel.PropertyChanged += OnPlayerListPropertyChanged;

        PlayerData = _playerListViewModel.PlayerData;

        _pairingListViewModel = new PairingListViewModel(
            _tournamentState,
            pairingService,
            RefreshCurrentRound,
            _showPairingError);
        _pairingListViewModel.PropertyChanged += OnPairingListPropertyChanged;

        PairingData = _pairingListViewModel.PairingData;
        UnpairedPlayers = _pairingListViewModel.UnpairedPlayers;

        _roundViewModel = new RoundViewModel(_tournamentState, RefreshRound);
        _roundViewModel.PropertyChanged += OnRoundPropertyChanged;
    }

    public ICollectionView PlayerData { get; }
    public ICollectionView PairingData { get; }
    public ICollectionView UnpairedPlayers { get; }

    public bool HasSelectedPairing => _pairingListViewModel.HasSelectedPairing;
    public Visibility SelectedPairingIsBye => _pairingListViewModel.SelectedPairingIsBye;
    public Visibility IsSuitableToDelete => _playerListViewModel.IsSuitableToDelete;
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
    public bool CanGoNextRound => _roundViewModel.CanGoNextRound;
    public bool CanGoPreviousRound => _roundViewModel.CanGoPreviousRound;
    public sbyte CurrentRoundNumber
    {
        get => _roundViewModel.CurrentRoundNumber;
        set => _roundViewModel.CurrentRoundNumber = value;
    }
    public string Title { get => "GoCarlos " + Utils.VERSION + " - Kolo " + (Tournament.CurrentRound + 1); }

    public IReadOnlyList<RoundMenuItem> RoundMenuItems => _roundViewModel.RoundMenuItems;
    public int DisplayedRoundCount => _roundViewModel.DisplayedRoundCount;

    public Visibility MM => CriteriaVisibility(CriteriaType.MMS);
    public Visibility SOS => CriteriaVisibility(CriteriaType.SOS);
    public Visibility SOSOS => CriteriaVisibility(CriteriaType.SSS);
    public Visibility SODOS => CriteriaVisibility(CriteriaType.SDS);

    private Visibility CriteriaVisibility(CriteriaType type) => Tournament.CriteriaSettings.Criterias
        .Any(c => c.Type == type) ? Visibility.Visible : Visibility.Collapsed;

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
        _pairingListViewModel.RefreshCollection(Tournament.Rounds[Tournament.CurrentRound]);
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

    public IRelayCommand AddPlayerWindowCommand => _playerListViewModel.AddPlayerWindowCommand;
    public IRelayCommand EditSelectedPlayerCommand => _playerListViewModel.EditSelectedPlayerCommand;
    public IRelayCommand DeleteSelectedPlayerCommand => _playerListViewModel.DeleteSelectedPlayerCommand;
    public IRelayCommand EditPlayerGroupCommand => _playerListViewModel.EditPlayerGroupCommand;
    public IRelayCommand<int> GeneratePlayersCommand => _playerListViewModel.GeneratePlayersCommand;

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

    public IRelayCommand MakeMsrPairingsCommand => _pairingListViewModel.MakeMsrPairingsCommand;
    public IRelayCommand MakePairingsCommand => _pairingListViewModel.MakePairingsCommand;
    public IRelayCommand DropPairingsCommand => _pairingListViewModel.DropPairingsCommand;
    public IRelayCommand MakePairingSelectionCommand => _pairingListViewModel.MakePairingSelectionCommand;
    public IRelayCommand EditSelectedPairingCommand => _pairingListViewModel.EditSelectedPairingCommand;
    public IRelayCommand SwapColorsCommand => _pairingListViewModel.SwapColorsCommand;
    public IRelayCommand EditPairingResultCommand => _pairingListViewModel.EditPairingResultCommand;
    public IRelayCommand DeleteSelectedPairingCommand => _pairingListViewModel.DeleteSelectedPairingCommand;

    [RelayCommand]
    private void ExportWallist() => ExportToFile(_playerListViewModel.Count == 0, "Prázdny wallist!",
        writer => TournamentExportWriter.WriteWallist(writer, Tournament, PlayerData.Cast<PlayerViewModel>()));

    [RelayCommand]
    private void ExportPairing() => ExportToFile(!_pairingListViewModel.Pairings.Any(), "Prázdne párovanie!",
        writer => TournamentExportWriter.WritePairings(writer, Tournament, _pairingListViewModel.Pairings));

    [RelayCommand]
    private void ExportEgd() => ExportToFile(_playerListViewModel.Count == 0, "Prázdny wallist!",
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

    public IRelayCommand IncreaseRoundCommand => _roundViewModel.IncreaseRoundCommand;
    public IRelayCommand DecreaseRoundCommand => _roundViewModel.DecreaseRoundCommand;
    public void GoToAndRefreshRound(sbyte round) => _roundViewModel.GoToAndRefreshRound(round);
    private void RefreshRound(sbyte round, sbyte previousRound)
    {
        bool isSameRound = round == previousRound;
        Pairing? selectedPairing = isSameRound ? SelectedPairing?.Pairing : null;
        Player? selectedPlayer = SelectedPlayer?.Player;

        CalculateCriteria();
        _playerListViewModel.RefreshCollection();
        _pairingListViewModel.RefreshCollection(Tournament.Rounds[round]);
        RestoreSelection(selectedPairing, selectedPlayer);
        CallPropertyChangedEvent();
    }

    private void RestoreSelection(Pairing? selectedPairing, Player? selectedPlayer)
    {
        PairingViewModel? newSelectedPairing = selectedPairing is null ? null : _pairingListViewModel
            .Pairings.FirstOrDefault(pvm => ReferenceEquals(pvm.Pairing, selectedPairing));

        if (!ReferenceEquals(SelectedPairing, newSelectedPairing))
        {
            SelectedPairing = null;
            SelectedPairing = newSelectedPairing;
        }

        PlayerViewModel? newSelectedPlayer = selectedPlayer is null
            ? null : _playerListViewModel.Players
                .FirstOrDefault(p => ReferenceEquals(p.Player, selectedPlayer));

        if (!ReferenceEquals(SelectedPlayer, newSelectedPlayer))
        {
            SelectedPlayer = null;
            SelectedPlayer = newSelectedPlayer;
        }
    }

    internal void RefreshCurrentRound() => _roundViewModel.RefreshCurrentRound();

    private void ClearObservables()
    {
        _playerListViewModel.Clear();
        _pairingListViewModel.Clear();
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

    private void OnPairingListPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PairingListViewModel.SelectedPairing)
            or nameof(PairingListViewModel.HasSelectedPairing)
            or nameof(PairingListViewModel.SelectedPairingIsBye) or "")
        {
            OnPropertyChanged(nameof(SelectedPairing));
            OnPropertyChanged(nameof(HasSelectedPairing));
            OnPropertyChanged(nameof(SelectedPairingIsBye));
            EditPairingResultCommand.NotifyCanExecuteChanged();
            DeleteSelectedPairingCommand.NotifyCanExecuteChanged();
        }
    }

    private void OnPlayerListPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PlayerListViewModel.SelectedPlayer)
            or nameof(PlayerListViewModel.IsSuitableToDelete) or "")
        {
            OnPropertyChanged(nameof(SelectedPlayer));
            OnPropertyChanged(nameof(IsSuitableToDelete));
            EditSelectedPlayerCommand.NotifyCanExecuteChanged();
            DeleteSelectedPlayerCommand.NotifyCanExecuteChanged();
        }
    }

    private void OnRoundPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(CurrentRoundNumber));
        OnPropertyChanged(nameof(CanGoNextRound));
        OnPropertyChanged(nameof(CanGoPreviousRound));
        OnPropertyChanged(nameof(RoundMenuItems));
        OnPropertyChanged(nameof(DisplayedRoundCount));
        OnPropertyChanged(nameof(Title));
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
            MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
        {
            Application.Current.MainWindow?.Close();
        }
    }
}
