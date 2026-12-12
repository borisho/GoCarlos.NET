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
using System;
using System.Linq;
using System.Windows;

namespace GoCarlos.NET.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly TournamentSettingsViewModel _settingsViewModel;
    private readonly PersistenceViewModel _persistenceViewModel;
    private readonly PlayerListViewModel _playerListViewModel;
    private readonly PairingListViewModel _pairingListViewModel;
    private readonly RoundViewModel _roundViewModel;

    private readonly ITournamentExportService _tournamentExportService;
    private readonly ITournamentState _tournamentState;
    private readonly IDialogService _dialogService;

    public TournamentSettingsViewModel TournamentSettings => _settingsViewModel;
    public PersistenceViewModel Persistence => _persistenceViewModel;
    public PlayerListViewModel PlayerList => _playerListViewModel;
    public PairingListViewModel PairingList => _pairingListViewModel;
    public RoundViewModel Round => _roundViewModel;
    public ITournamentState TournamentState => _tournamentState;
    public Tournament Tournament => _tournamentState.Tournament;
    public string Title { get => "GoCarlos " + Utils.VERSION + " - Kolo " + (Tournament.CurrentRound + 1); }

    public event EventHandler? CloseRequested;

    public MainViewModel(
        ITournamentExportService tournamentExportService,
        PersistenceViewModel persistenceViewModel,
        ITournamentState tournamentState,
        IPairingService pairingService,
        IDialogService dialogService,
        INotificationService notificationService,
        IEgdSelectionDialogService selectionDialogService,
        IEgdService egdService)
    {
        ArgumentNullException.ThrowIfNull(tournamentExportService);
        ArgumentNullException.ThrowIfNull(persistenceViewModel);
        ArgumentNullException.ThrowIfNull(tournamentState);
        ArgumentNullException.ThrowIfNull(pairingService);
        ArgumentNullException.ThrowIfNull(dialogService);
        ArgumentNullException.ThrowIfNull(notificationService);
        ArgumentNullException.ThrowIfNull(selectionDialogService);
        ArgumentNullException.ThrowIfNull(egdService);

        if (!ReferenceEquals(persistenceViewModel.TournamentState, tournamentState))
            throw new ArgumentException("The persistence view model must use the same tournament state.",
                nameof(persistenceViewModel));

        _tournamentExportService = tournamentExportService;
        _persistenceViewModel = persistenceViewModel;
        _tournamentState = tournamentState;
        _dialogService = dialogService;

        _playerListViewModel = new PlayerListViewModel(
            _tournamentState,
            _dialogService,
            notificationService,
            selectionDialogService,
            egdService,
            () => _tournamentState.NotifyChanged(TournamentChangeType.PlayersChanged
            | TournamentChangeType.CriteriaChanged
            | TournamentChangeType.PairingsChanged));

        _pairingListViewModel = new PairingListViewModel(
            _tournamentState,
            pairingService,
            _dialogService,
            () => _tournamentState.NotifyChanged(TournamentChangeType.CriteriaChanged
            | TournamentChangeType.PairingsChanged),
            message => notificationService.ShowError(message, "Chyba párovania!"));

        _roundViewModel = new RoundViewModel(_tournamentState, RefreshRound);
        _roundViewModel.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Title));

        _settingsViewModel = new TournamentSettingsViewModel(
            _tournamentState,
            notificationService,
            _dialogService,
            () =>
            {
                _roundViewModel.RefreshTournamentPresentation();
                _tournamentState.NotifyChanged(TournamentChangeType.CriteriaChanged
                | TournamentChangeType.RoundChanged);
            });

        _tournamentState.TournamentStateChanged += OnTournamentStateChanged;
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

        bool criteriaAffected = (changes
                & (TournamentChangeType.CriteriaChanged
                | TournamentChangeType.PairingsChanged
                | TournamentChangeType.RoundChanged)) != 0;

        if (criteriaAffected) CalculateCriteria();

        if (tournamentReplaced || criteriaAffected)
            _pairingListViewModel.RefreshCollection(Tournament.Rounds[Tournament.CurrentRound]);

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
        if (Application.Current?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            _ = dispatcher.InvokeAsync(() => ApplyTournamentStateChanged(e));
            return;
        }
        ApplyTournamentStateChanged(e);
    }

    private void ApplyTournamentStateChanged(TournamentStateChangedEventArgs e) =>
        RefreshPresentation(e.Changes,
            _pairingListViewModel.SelectedPairing?.Pairing,
            _playerListViewModel.SelectedPlayer?.Player);

    private void CalculateCriteria() => Tournament.CalculateCriteria(Tournament.CriteriaRound);

    private void CallPropertyChangedEvent()
    {
        OnPropertyChanged(string.Empty);
        OnPropertyChanged(nameof(Title));
        _roundViewModel.IncreaseRoundCommand.NotifyCanExecuteChanged();
        _roundViewModel.DecreaseRoundCommand.NotifyCanExecuteChanged();
        _playerListViewModel.DeleteSelectedPlayerCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void Exit() => CloseRequested?.Invoke(this, EventArgs.Empty);
}
