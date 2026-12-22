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
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.ViewModels.Records;
using System;
using System.Linq;

namespace GoCarlos.NET.ViewModels;

/// <summary>
/// View model for the main window. It creates the child view models for players, pairings,
/// rounds and settings, and keeps them in sync with the shared <see cref="ITournamentState"/>.
/// </summary>
/// <remarks>
/// Changes are reported through <see cref="ITournamentState.TournamentStateChanged"/>. This view model
/// reacts by recalculating criteria and refreshing the lists, always on the UI thread.
/// </remarks>
public partial class MainViewModel : ObservableObject
{
    private readonly ITournamentExportService _tournamentExportService;
    private readonly ITournamentState _tournamentState;
    private readonly IUiDispatcher _uiDispatcher;
    private readonly IDialogService _dialogService;
    private readonly ICriteriaCalculator _criteriaCalculator;

    private readonly TournamentSettingsViewModel _settingsViewModel;
    private readonly PersistenceViewModel _persistenceViewModel;
    private readonly PlayerListViewModel _playerListViewModel;
    private readonly PairingListViewModel _pairingListViewModel;
    private readonly RoundViewModel _roundViewModel;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainViewModel"/> class and its child view models.
    /// </summary>
    /// <param name="tournamentExportService">Exports the wallist, pairings and EGD results.</param>
    /// <param name="persistenceViewModel">The persistence view model. It must use the same <paramref name="tournamentState"/>.</param>
    /// <param name="tournamentState">The shared state that holds the open tournament.</param>
    /// <param name="uiDispatcher">Dispatches presentation updates to the UI thread.</param>
    /// <param name="pairingService">Generates pairings.</param>
    /// <param name="dialogService">Opens the player, pairing and settings windows.</param>
    /// <param name="notificationService">Shows message boxes.</param>
    /// <param name="selectionDialogService">Lets the user pick one player from several EGD results.</param>
    /// <param name="egdService">Searches the EGD player database.</param>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="persistenceViewModel"/> uses a different <see cref="ITournamentState"/> than <paramref name="tournamentState"/>.
    /// </exception>
    public MainViewModel(
        ITournamentExportService tournamentExportService,
        PersistenceViewModel persistenceViewModel,
        ITournamentState tournamentState,
        IUiDispatcher uiDispatcher,
        IPairingService pairingService,
        IDialogService dialogService,
        INotificationService notificationService,
        IEgdSelectionDialogService selectionDialogService,
        IEgdService egdService,
        ICriteriaCalculator criteriaCalculator)
    {
        ArgumentNullException.ThrowIfNull(tournamentExportService);
        ArgumentNullException.ThrowIfNull(persistenceViewModel);
        ArgumentNullException.ThrowIfNull(tournamentState);
        ArgumentNullException.ThrowIfNull(uiDispatcher);
        ArgumentNullException.ThrowIfNull(pairingService);
        ArgumentNullException.ThrowIfNull(dialogService);
        ArgumentNullException.ThrowIfNull(notificationService);
        ArgumentNullException.ThrowIfNull(selectionDialogService);
        ArgumentNullException.ThrowIfNull(egdService);
        ArgumentNullException.ThrowIfNull(criteriaCalculator);

        if (!ReferenceEquals(persistenceViewModel.TournamentState, tournamentState))
        {
            throw new ArgumentException(
                "The persistence view model must use the same tournament state.",
                nameof(persistenceViewModel));
        }

        _tournamentExportService = tournamentExportService;
        _persistenceViewModel = persistenceViewModel;
        _tournamentState = tournamentState;
        _uiDispatcher = uiDispatcher;
        _dialogService = dialogService;
        _criteriaCalculator = criteriaCalculator;

        _playerListViewModel = new PlayerListViewModel(
            _tournamentState,
            _dialogService,
            notificationService,
            selectionDialogService,
            egdService,
            () => _tournamentState.NotifyChanged(
                TournamentChangeType.PlayersChanged
                | TournamentChangeType.CriteriaChanged
                | TournamentChangeType.PairingsChanged));

        _pairingListViewModel = new PairingListViewModel(
            _tournamentState,
            pairingService,
            _dialogService,
            () => _tournamentState.NotifyChanged(
                TournamentChangeType.CriteriaChanged
                | TournamentChangeType.PairingsChanged),
            message => notificationService.ShowError(message, "Chyba párovania!"),
            notificationService.Confirm,
            message => notificationService.ShowWarning(message, "Opakované zápasy"));

        _roundViewModel = new RoundViewModel(_tournamentState, RefreshRound);
        _roundViewModel.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Title));

        _settingsViewModel = new TournamentSettingsViewModel(
            _tournamentState,
            notificationService,
            _dialogService,
            () =>
            {
                _roundViewModel.RefreshTournamentPresentation();
                _tournamentState.NotifyChanged(
                    TournamentChangeType.CriteriaChanged
                    | TournamentChangeType.RoundChanged);
            });

        _tournamentState.TournamentStateChanged += OnTournamentStateChanged;
    }

    /// <summary>
    /// Gets the view model for the tournament settings shown in the main window.
    /// </summary>
    public TournamentSettingsViewModel TournamentSettings => _settingsViewModel;

    /// <summary>
    /// Gets the view model that creates, loads and saves tournaments.
    /// </summary>
    public PersistenceViewModel Persistence => _persistenceViewModel;

    /// <summary>
    /// Gets the view model for the player list (wallist).
    /// </summary>
    public PlayerListViewModel PlayerList => _playerListViewModel;

    /// <summary>
    /// Gets the view model for the pairings of the current round.
    /// </summary>
    public PairingListViewModel PairingList => _pairingListViewModel;

    /// <summary>
    /// Gets the view model for switching between rounds.
    /// </summary>
    public RoundViewModel Round => _roundViewModel;

    /// <summary>
    /// Gets the shared state that holds the open tournament.
    /// </summary>
    public ITournamentState TournamentState => _tournamentState;

    /// <summary>
    /// Gets the tournament that is currently open.
    /// </summary>
    public Tournament Tournament => _tournamentState.Tournament;

    /// <summary>
    /// Gets the window title with the application version and the current round number.
    /// </summary>
    public string Title => $"GoCarlos {Utils.VERSION} - Kolo {Tournament.CurrentRound + 1}";

    /// <summary>
    /// Occurs when the user chooses to exit. The window handles it by starting its normal close,
    /// which asks for confirmation and waits for running saves or loads.
    /// </summary>
    public event EventHandler? CloseRequested;

    /// <summary>
    /// Exports the current wallist, in the order shown in the player list.
    /// </summary>
    [RelayCommand]
    private void ExportWallist() => _tournamentExportService.ExportWallist(Tournament,
        _playerListViewModel.PlayerData.Cast<PlayerViewModel>());

    /// <summary>
    /// Exports the pairings of the current round.
    /// </summary>
    [RelayCommand]
    private void ExportPairing() => _tournamentExportService.ExportPairings(Tournament,
        _pairingListViewModel.Pairings);

    /// <summary>
    /// Exports the results in the EGD format, in the order shown in the player list.
    /// </summary>
    [RelayCommand]
    private void ExportEgd() => _tournamentExportService.ExportEgd(Tournament,
        _playerListViewModel.PlayerData.Cast<PlayerViewModel>());

    /// <summary>
    /// Asks the window to close by raising <see cref="CloseRequested"/>.
    /// </summary>
    [RelayCommand]
    private void Exit() => CloseRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Refreshes the view after the user switched rounds.
    /// </summary>
    /// <remarks>
    /// The selected player is kept. The selected pairing is kept only if the round did not change,
    /// because pairings belong to a round.
    /// </remarks>
    /// <param name="round">The new current round.</param>
    /// <param name="previousRound">The round before the switch.</param>
    private void RefreshRound(sbyte round, sbyte previousRound)
    {
        bool isSameRound = round == previousRound;
        Pairing? selectedPairing = isSameRound ? _pairingListViewModel.SelectedPairing?.Pairing : null;
        Player? selectedPlayer = _playerListViewModel.SelectedPlayer?.Player;

        RefreshPresentation(TournamentChangeType.RoundChanged, selectedPairing, selectedPlayer);
    }

    /// <summary>
    /// Updates the child view models for the given kinds of changes.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>A replaced tournament clears the selection and reloads players, rounds and settings.</item>
    /// <item>Player, criteria, pairing or round changes recalculate the criteria and refresh the pairing list.</item>
    /// <item>Any change refreshes the player list.</item>
    /// </list>
    /// Afterwards the previous selection is restored, unless the tournament was replaced,
    /// and all bindings are refreshed.
    /// </remarks>
    /// <param name="changes">The kinds of changes that were made.</param>
    /// <param name="selectedPairing">The pairing to select again after the refresh, if it still exists.</param>
    /// <param name="selectedPlayer">The player to select again after the refresh, if it still exists.</param>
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

        bool criteriaAffected = tournamentReplaced || (changes & (
            TournamentChangeType.PlayersChanged
            | TournamentChangeType.CriteriaChanged
            | TournamentChangeType.PairingsChanged
            | TournamentChangeType.RoundChanged)) != 0;

        if (criteriaAffected)
        {
            CalculateCriteria();
        }

        if (tournamentReplaced || criteriaAffected)
        {
            _pairingListViewModel.RefreshCollection(Tournament.Rounds[Tournament.CurrentRound]);
        }

        bool playerListAffected = tournamentReplaced || (changes & (
            TournamentChangeType.PlayersChanged
            | TournamentChangeType.CriteriaChanged
            | TournamentChangeType.PairingsChanged
            | TournamentChangeType.RoundChanged)) != 0;

        if (playerListAffected)
        {
            _playerListViewModel.RefreshCollection();
        }

        if (!tournamentReplaced)
        {
            RestoreSelection(selectedPairing, selectedPlayer);
        }

        CallPropertyChangedEvent();
    }

    /// <summary>
    /// Selects again the view models that wrap <paramref name="selectedPairing"/> and <paramref name="selectedPlayer"/>,
    /// because refreshing the lists creates new view model instances.
    /// </summary>
    /// <remarks>
    /// The selection is set to <see langword="null"/> first, so the change is always reported to the view.
    /// If an item no longer exists, nothing is selected.
    /// </remarks>
    /// <param name="selectedPairing">The pairing that was selected, or <see langword="null"/>.</param>
    /// <param name="selectedPlayer">The player that was selected, or <see langword="null"/>.</param>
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

    /// <summary>
    /// Handles <see cref="ITournamentState.TournamentStateChanged"/>.
    /// </summary>
    /// <remarks>
    /// The event can be raised on a background thread, for example after a load. In that case the
    /// refresh is queued on the UI thread instead of running directly.
    /// </remarks>
    /// <param name="sender">The tournament state.</param>
    /// <param name="e">The kinds of changes.</param>
    private void OnTournamentStateChanged(object? sender, TournamentStateChangedEventArgs e)
    {
        if (!_uiDispatcher.CheckAccess())
        {
            _uiDispatcher.Post(() => ApplyTournamentStateChanged(e));
            return;
        }

        ApplyTournamentStateChanged(e);
    }

    /// <summary>
    /// Refreshes the view for a state change and keeps the current selection.
    /// </summary>
    /// <param name="e">The kinds of changes.</param>
    private void ApplyTournamentStateChanged(TournamentStateChangedEventArgs e) =>
        RefreshPresentation(e.Changes,
            _pairingListViewModel.SelectedPairing?.Pairing,
            _playerListViewModel.SelectedPlayer?.Player);

    /// <summary>
    /// Recalculates the criteria of all players up to the tournament's criteria round.
    /// </summary>
    private void CalculateCriteria() =>
        _criteriaCalculator.Calculate(Tournament, Tournament.CriteriaRound);

    /// <summary>
    /// Refreshes all bindings to this view model and updates whether the round and delete commands can run.
    /// </summary>
    private void CallPropertyChangedEvent()
    {
        OnPropertyChanged(string.Empty);
        OnPropertyChanged(nameof(Title));
        _roundViewModel.IncreaseRoundCommand.NotifyCanExecuteChanged();
        _roundViewModel.DecreaseRoundCommand.NotifyCanExecuteChanged();
        _playerListViewModel.DeleteSelectedPlayerCommand.NotifyCanExecuteChanged();
    }
}
