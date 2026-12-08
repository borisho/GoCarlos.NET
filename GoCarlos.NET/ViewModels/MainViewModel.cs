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
using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Models.Records;
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.Services.Impl;
using Newtonsoft.Json;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace GoCarlos.NET.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly TournamentSettingsViewModel _settingsViewModel;
    private readonly PlayerListViewModel _playerListViewModel;
    private readonly PairingListViewModel _pairingListViewModel;
    private readonly RoundViewModel _roundViewModel;

    private readonly ITournamentExportService _tournamentExportService;
    private readonly ITournamentFileService _tournamentFileService;
    private readonly ITournamentState _tournamentState;
    private readonly IDialogService _dialogService;

    private readonly Action<string> _showPersistenceError;
    private readonly SemaphoreSlim _persistenceSemaphore = new(1, 1);
    private readonly Lock _activePersistenceLock = new();

    private TaskCompletionSource? _activePersistenceCompletion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BarVisibility))]
    public partial bool IsPersistenceOperationInProgress { get; set; }

    [ObservableProperty]
    public partial int PersistenceProgress { get; set; }

    [ObservableProperty]
    public partial string PersistenceStatus { get; set; } = string.Empty;
    public TournamentSettingsViewModel TournamentSettings => _settingsViewModel;
    public PlayerListViewModel PlayerList => _playerListViewModel;
    public PairingListViewModel PairingList => _pairingListViewModel;
    public RoundViewModel Round => _roundViewModel;
    public ITournamentState TournamentState => _tournamentState;
    public Tournament Tournament => _tournamentState.Tournament;
    public string Title { get => "GoCarlos " + Utils.VERSION + " - Kolo " + (Tournament.CurrentRound + 1); }
    public Visibility BarVisibility => IsPersistenceOperationInProgress ? Visibility.Visible : Visibility.Collapsed;

    public MainViewModel(ITournamentFileService tournamentFileService) : this(
        new TournamentExportService(),
        tournamentFileService,
        new TournamentState(new(5)),
        new PairingService(),
        ShowPersistenceError,
        ShowPairingError)
    {
    }

    public MainViewModel(
        ITournamentFileService tournamentFileService,
        ITournamentState tournamentState)
        : this(new TournamentExportService(),
              tournamentFileService,
              tournamentState,
              new PairingService(),
              ShowPersistenceError,
              ShowPairingError)
    {
    }

    public MainViewModel(
        ITournamentExportService tournamentExportService,
        ITournamentFileService tournamentFileService,
        ITournamentState tournamentState)
        : this(tournamentExportService,
              tournamentFileService,
              tournamentState,
              new PairingService(),
              ShowPersistenceError,
              ShowPairingError)
    {
    }

    internal MainViewModel(
        ITournamentFileService tournamentFileService,
        Action<string> showPersistenceError)
        : this(new TournamentExportService(),
              tournamentFileService,
              new TournamentState(new(5)),
              new PairingService(),
              showPersistenceError,
              ShowPairingError)
    {
    }

    internal MainViewModel(
        ITournamentFileService tournamentFileService,
        Action<string> showPersistenceError,
        Action<string> showPairingError)
        : this(new TournamentExportService(),
              tournamentFileService,
              new TournamentState(new(5)),
              new PairingService(),
              showPersistenceError,
              showPairingError)
    {
    }

    internal MainViewModel(
        ITournamentExportService tournamentExportService,
        ITournamentFileService tournamentFileService,
        ITournamentState tournamentState,
        IPairingService pairingService,
        Action<string> showPersistenceError,
        Action<string> showPairingError,
        IDialogService? dialogService = null)
    {
        ArgumentNullException.ThrowIfNull(tournamentExportService);
        ArgumentNullException.ThrowIfNull(tournamentFileService);
        ArgumentNullException.ThrowIfNull(tournamentState);
        ArgumentNullException.ThrowIfNull(pairingService);

        _tournamentExportService = tournamentExportService;
        _tournamentFileService = tournamentFileService;
        _tournamentState = tournamentState;

        _showPersistenceError = showPersistenceError;
        _dialogService = dialogService ?? new WpfDialogService();

        SetTournament(_tournamentState.Tournament);

        _playerListViewModel = new PlayerListViewModel(
            _tournamentState,
            _dialogService,
            () => _tournamentState.NotifyChanged(TournamentChangeType.PlayersChanged
            | TournamentChangeType.CriteriaChanged
            | TournamentChangeType.PairingsChanged));

        _pairingListViewModel = new PairingListViewModel(
            _tournamentState,
            pairingService,
            _dialogService,
            () => _tournamentState.NotifyChanged(TournamentChangeType.CriteriaChanged
            | TournamentChangeType.PairingsChanged),
            showPairingError);

        _roundViewModel = new RoundViewModel(_tournamentState, RefreshRound);
        _roundViewModel.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Title));

        _settingsViewModel = new TournamentSettingsViewModel(
            _tournamentState,
            () => _tournamentState.NotifyChanged(TournamentChangeType.CriteriaChanged
            | TournamentChangeType.RoundChanged),
            _showPersistenceError,
            _dialogService);

        _tournamentState.TournamentStateChanged += OnTournamentStateChanged;
    }

    [RelayCommand]
    private void CreateNewTournament()
    {
        if (_dialogService.Confirm("Vytvoriť nový turnaj? Neuložené zmeny budú stratené!",
            "Vytvoriť nový turnaj"))
            ReplaceTournament(new(5));
    }

    private void ReplaceTournament(Tournament tournament)
    {
        _playerListViewModel.SelectedPlayer = null;
        _pairingListViewModel.SelectedPairing = null;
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
            catch (OperationCanceledException)
            {
                _showPersistenceError("\"Nepodarilo sa načítať turnaj zo súboru: operácia trvala viac ako 30 sekúnd.");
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
    }

    private static void ShowPersistenceError(string message) => new WpfDialogService().ShowError(message, "Chyba!");

    private static void ShowPairingError(string message) => new WpfDialogService().ShowError(message, "Chyba párovania!");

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
    private void ExportWallist() => _tournamentExportService.ExportWallist(Tournament,
        _playerListViewModel.PlayerData.Cast<PlayerViewModel>());
    [RelayCommand]
    private void ExportPairing() => _tournamentExportService.ExportPairings(Tournament,
        _pairingListViewModel.Pairings);
    [RelayCommand]
    private void ExportEgd() => _tournamentExportService.ExportEgd(Tournament,
        _playerListViewModel.PlayerData.Cast<PlayerViewModel>());

    private void RefreshRound(sbyte round, sbyte previousRound)
    {
        bool isSameRound = round == previousRound;
        Pairing? selectedPairing = isSameRound ? _pairingListViewModel.SelectedPairing?.Pairing : null;
        Player? selectedPlayer = _playerListViewModel.SelectedPlayer?.Player;

        RefreshPresentation(TournamentChangeType.RoundChanged, selectedPairing, selectedPlayer);
    }

    private void RefreshPresentation(
        TournamentChangeType changes,
        Pairing? selectedPairing = null,
        Player? selectedPlayer = null)
    {
        bool tournamentReplaced = (changes & TournamentChangeType.TournamentReplaced) != 0;
        if (tournamentReplaced)
        {
            _playerListViewModel.SelectedPlayer = null;
            _pairingListViewModel.SelectedPairing = null;
            _playerListViewModel.Reload();
            _roundViewModel.RefreshTournamentPresentation();
            _settingsViewModel.RefreshTournamentPresentation();
        }

        if (tournamentReplaced || (changes
                & (TournamentChangeType.CriteriaChanged
                | TournamentChangeType.PairingsChanged
                | TournamentChangeType.RoundChanged)) != 0)
        {
            CalculateCriteria();
            _pairingListViewModel.RefreshCollection(Tournament.Rounds[Tournament.CurrentRound]);
        }

        if (tournamentReplaced || (changes
                & (TournamentChangeType.PlayersChanged
                | TournamentChangeType.CriteriaChanged
                | TournamentChangeType.PairingsChanged
                | TournamentChangeType.RoundChanged)) != 0)
            _playerListViewModel.RefreshCollection();

        if (!tournamentReplaced) RestoreSelection(selectedPairing, selectedPlayer);

        CallPropertyChangedEvent();
    }

    private void RestoreSelection(Pairing? selectedPairing, Player? selectedPlayer)
    {
        PairingViewModel? newSelectedPairing = selectedPairing is null ? null : _pairingListViewModel
            .Pairings.FirstOrDefault(pvm => ReferenceEquals(pvm.Pairing, selectedPairing));

        if (!ReferenceEquals(_pairingListViewModel.SelectedPairing, newSelectedPairing))
        {
            _pairingListViewModel.SelectedPairing = null;
            _pairingListViewModel.SelectedPairing = newSelectedPairing;
        }

        PlayerViewModel? newSelectedPlayer = selectedPlayer is null
            ? null : _playerListViewModel.Players
                .FirstOrDefault(p => ReferenceEquals(p.Player, selectedPlayer));

        if (!ReferenceEquals(_playerListViewModel.SelectedPlayer, newSelectedPlayer))
        {
            _playerListViewModel.SelectedPlayer = null;
            _playerListViewModel.SelectedPlayer = newSelectedPlayer;
        }
    }

    private void OnTournamentStateChanged(object? sender, TournamentStateChangedEventArgs e)
    {
        Pairing? selectedPairing = (e.Changes & TournamentChangeType.TournamentReplaced) == 0
            ? _pairingListViewModel.SelectedPairing?.Pairing : null;
        Player? selectedPlayer = (e.Changes & TournamentChangeType.TournamentReplaced) == 0
            ? _playerListViewModel.SelectedPlayer?.Player : null;

        RefreshPresentation(e.Changes, selectedPairing, selectedPlayer);
    }

    private void CalculateCriteria() => Tournament.CalculateCriteria(GetCriteriaRound(Tournament));

    private static sbyte GetCriteriaRound(Tournament t) => t.CountCurrentRound
        ? (sbyte)(t.CurrentRound + 1) : t.CurrentRound;

    private void CallPropertyChangedEvent()
    {
        OnPropertyChanged(string.Empty);
        OnPropertyChanged(nameof(Title));
        _roundViewModel.IncreaseRoundCommand.NotifyCanExecuteChanged();
        _roundViewModel.DecreaseRoundCommand.NotifyCanExecuteChanged();
        _playerListViewModel.DeleteSelectedPlayerCommand.NotifyCanExecuteChanged();
    }

    private void SetTournament(Tournament newTournament)
    {
        ArgumentNullException.ThrowIfNull(newTournament);

        if (!ReferenceEquals(_tournamentState.Tournament, newTournament))
        {
            _tournamentState.Replace(newTournament);
        }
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

    private void UpdatePersistenceProgress(int progress) => PersistenceProgress = Math.Clamp(progress, 0, 100);

    [RelayCommand]
    private void Exit()
    {
        if (_dialogService.Confirm("Ukončiť program? Neuložené zmeny budú navždy stratené!",
            "Ukončiť program"))
            Application.Current.MainWindow?.Close();
    }
}
