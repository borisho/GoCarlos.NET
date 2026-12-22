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
using GoCarlos.NET.Pairings;
using GoCarlos.NET.Pairings.Records;
using GoCarlos.NET.Services.Api;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Data;

namespace GoCarlos.NET.ViewModels;

/// <summary>
/// View model for the pairings of the current round and the players who are not paired yet.
/// It generates, edits and deletes pairings.
/// </summary>
/// <remarks>
/// Changes are made directly to the current <see cref="Round"/>. Afterwards the refresh callback passed to
/// the constructor is called, which reports the change to the shared tournament state.
/// </remarks>
public sealed partial class PairingListViewModel : ObservableObject
{
    private readonly ITournamentState _tournamentState;
    private readonly IPairingService _pairingService;
    private readonly IDialogService _dialogService;

    /// <summary>
    /// Called after the current round was changed, so the whole view is refreshed.
    /// </summary>
    private readonly Action _refreshCurrentRound;

    /// <summary>
    /// Shows a pairing error to the user.
    /// </summary>
    private readonly Action<string> _showPairingError;
    private readonly Func<string, string, bool> _confirmRematches;

    /// <summary>
    /// Show a pairing warning to the user.
    /// </summary>
    private readonly Action<string>? _showPairingWarning;

    private readonly ObservableCollection<PairingViewModel> _pairings = [];
    private readonly ObservableCollection<PlayerViewModel> _unpairedPlayers = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="PairingListViewModel"/> class and loads the current round.
    /// </summary>
    /// <param name="tournamentState">The shared state that holds the open tournament.</param>
    /// <param name="pairingService">Generates pairings.</param>
    /// <param name="dialogService">Opens the pairing window.</param>
    /// <param name="refreshCurrentRound">Called after the current round was changed.</param>
    /// <param name="showPairingError">Shows a pairing error to the user.</param>
    /// <param name="confirmRematches">Asks whether rematches are allowed after a no-rematch attempt fails.</param>
    /// <param name="showPairingWarning">Optional. Shows a pairing warning to the user.</param>
    /// <exception cref="ArgumentNullException">Any required argument is <see langword="null"/>.</exception>
    public PairingListViewModel(
        ITournamentState tournamentState,
        IPairingService pairingService,
        IDialogService dialogService,
        Action refreshCurrentRound,
        Action<string> showPairingError,
        Func<string, string, bool> confirmRematches,
        Action<string>? showPairingWarning = null)
    {
        ArgumentNullException.ThrowIfNull(tournamentState);
        ArgumentNullException.ThrowIfNull(pairingService);
        ArgumentNullException.ThrowIfNull(dialogService);
        ArgumentNullException.ThrowIfNull(refreshCurrentRound);
        ArgumentNullException.ThrowIfNull(confirmRematches);
        ArgumentNullException.ThrowIfNull(showPairingError);

        _tournamentState = tournamentState;
        _pairingService = pairingService;
        _dialogService = dialogService;
        _refreshCurrentRound = refreshCurrentRound;
        _showPairingError = showPairingError;
        _confirmRematches = confirmRematches;
        _showPairingWarning = showPairingWarning;

        PairingData = CollectionViewSource.GetDefaultView(_pairings);
        PairingData.SortDescriptions.Add(new SortDescription(nameof(PairingViewModel.Board), ListSortDirection.Ascending));

        UnpairedPlayers = CollectionViewSource.GetDefaultView(_unpairedPlayers);
        UnpairedPlayers.SortDescriptions.Add(new SortDescription(nameof(PlayerViewModel.Score), ListSortDirection.Descending));
        UnpairedPlayers.SortDescriptions.Add(new SortDescription(nameof(PlayerViewModel.Gor), ListSortDirection.Descending));

        RefreshCollection(_tournamentState.Tournament.Rounds[_tournamentState.Tournament.CurrentRound]);
    }

    /// <summary>
    /// Gets the pairings of the current round, sorted by board number.
    /// </summary>
    public ICollectionView PairingData { get; }

    /// <summary>
    /// Gets the players without a pairing in the current round, sorted by score and then by rating, highest first.
    /// </summary>
    public ICollectionView UnpairedPlayers { get; }

    /// <summary>
    /// Gets or sets the pairing selected in the list, or <see langword="null"/> if none is selected.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedPairing), nameof(SelectedPairingIsBye))]
    [NotifyCanExecuteChangedFor(nameof(EditPairingResultCommand))]
    public partial PairingViewModel? SelectedPairing { get; set; }

    /// <summary>
    /// Gets a value indicating whether a pairing is selected.
    /// </summary>
    public bool HasSelectedPairing => SelectedPairing is not null;

    /// <summary>
    /// Gets <see cref="Visibility.Visible"/> when a pairing is selected and neither player is the BYE player;
    /// otherwise <see cref="Visibility.Collapsed"/>.
    /// </summary>
    public Visibility SelectedPairingIsBye => SelectedPairing is { IsByePairing: false }
    ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// Gets the pairing view models of the current round, unsorted.
    /// </summary>
    public IEnumerable<PairingViewModel> Pairings => _pairings;

    /// <summary>
    /// Rebuilds the pairing and unpaired player lists from <paramref name="round"/>.
    /// </summary>
    /// <remarks>
    /// New view models are created for all items. The selected pairing is selected again if it still exists.
    /// </remarks>
    /// <param name="round">The round to show.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="round"/> is <see langword="null"/>.
    /// </exception>
    public void RefreshCollection(Round round)
    {
        ArgumentNullException.ThrowIfNull(round);

        Pairing? selectedPairing = SelectedPairing?.Pairing;
        if (selectedPairing is not null)
            SelectedPairing = null;

        ClearPairingViewModels();
        _unpairedPlayers.Clear();

        foreach (Pairing pairing in round.Pairings)
        {
            PairingViewModel viewModel = new(pairing);
            viewModel.DeletePairingRequested += OnSelectedPairingDelete;
            _pairings.Add(viewModel);
        }

        foreach (Player player in round.UnpairedPlayers)
            _unpairedPlayers.Add(new(_tournamentState, player));

        SelectedPairing = selectedPairing is null ? null : _pairings.FirstOrDefault(pvm
            => ReferenceEquals(pvm.Pairing, selectedPairing));
    }

    /// <summary>
    /// Pairs all unpaired players with the original GoCarlos (MSR) algorithm.
    /// </summary>
    /// <remarks>
    /// The BYE player is added when the number of players is odd. The pairings are added with fixed
    /// handicap settings instead of the tournament's. Errors are shown to the user.
    /// </remarks>
    [RelayCommand]
    private void MakeMsrPairings()
    {
        Tournament tournament = _tournamentState.Tournament;
        List<Player> players = [.. Utils.GetOrderedPlayerList(
            tournament.CriteriaSettings,
            [.. _unpairedPlayers.Select(pvm => pvm.Player)],
            tournament.CountCurrentRound,
            tournament.CriteriaRound)];

        // Add the BYE player if the number of players is odd
        if (players.Count % 2 == 1) players.Add(tournament.ByePlayer);

        try
        {
            List<(PlayerWrapper P1, PlayerWrapper P2)>? pairings = _pairingService.GenerateMsr(players);
            if (pairings is null)
            {
                _showPairingError("Nepodarilo sa vytvoriť párovanie pre zadaných hráčov!");
                return;
            }

            if (pairings.Count == 0) return;

            Round currentRound = tournament.Rounds[tournament.CurrentRound];
            foreach ((PlayerWrapper p1, PlayerWrapper p2) in pairings)
                _ = currentRound.AddPairing(p1.Player, p2.Player, 9, true, true);

            currentRound.ResetBoardNumbers();
            _refreshCurrentRound();
        }
        catch (Exception ex)
        {
            HandlePairingError(ex);
        }
    }

    /// <summary>
    /// Pairs all unpaired players with the tournament's pairing settings.
    /// </summary>
    [RelayCommand]
    private void MakePairings()
    {
        MakePairings([.. _unpairedPlayers.Select(pvm => pvm.Player)]);
    }


    /// <summary>Pairs only the unpaired players selected in the list.</summary>
    /// <param name="obj">
    /// The selected items of the list, as an <see cref="IList"/> of <see cref="PlayerViewModel"/>.
    /// </param>
    [RelayCommand]
    private void MakePairingSelection(object? obj)
    {
        if (obj is IList list)
            MakePairings([.. list.OfType<PlayerViewModel>().Select(pvm => pvm.Player)]);
    }

    /// <summary>
    /// Pairs <paramref name="playersToPair"/> with the tournament's pairing settings and adds the pairings to the current round.
    /// </summary>
    /// <remarks>
    /// The players are ordered by the tournament criteria, and the BYE player is added when the number is odd.
    /// Nothing happens if the list is empty or the user cancels. Errors are shown to the user.
    /// </remarks>
    /// <param name="playersToPair">The players to pair.</param>
    private void MakePairings(List<Player> playersToPair)
    {
        if (playersToPair.Count == 0) return;

        Tournament tournament = _tournamentState.Tournament;
        Round currentRound = tournament.Rounds[tournament.CurrentRound];
        PairParameters parameters = new(currentRound,
            tournament.AvoidSameCityPairing,
            tournament.HandicapReduction,
            tournament.HandicapBasedMm,
            tournament.HandicapMaxNine,
            tournament.TopGroupPairingMethod,
            tournament.PairingMethod,
            tournament.AdditionMethod);

        List<Player> players = [.. Utils.GetOrderedPlayerList(
            tournament.CriteriaSettings,
            playersToPair,
            tournament.CountCurrentRound,
            tournament.CriteriaRound)];

        try
        {
            PairingGenerationResult result = _pairingService.Generate(
                parameters,
                players,
                tournament.ByePlayer,
                allowRematches: false);
            if (result.Status == PairingGenerationStatus.NoValidPairing)
            {
                string message = GetRematchConfirmationMessage(players, tournament.ByePlayer);
                if (!_confirmRematches(message, "Kolízia pri párovaní!")) return;

                result = _pairingService.Generate(
                    parameters,
                    players,
                    tournament.ByePlayer,
                    allowRematches: true);
                if (result.Status == PairingGenerationStatus.NoValidPairing)
                {
                    _showPairingError("Nepodarilo sa vytvoriť párovanie pre zadaných hráčov!");
                    return;
                }
            }

            if (result.Status == PairingGenerationStatus.ByeAlreadyAssigned)
            {
                _showPairingError("Niektorý hráč už pauzuje v tomto kole! Vyberte párny počet hráčov.");
                return;
            }

            if (result.Pairings.Count == 0) return;

            foreach ((PlayerWrapper P1, PlayerWrapper P2) in result.Pairings)
                _ = currentRound.AddPairing(P1.Player, P2.Player,
                    tournament.HandicapReduction,
                    tournament.HandicapBasedMm,
                    tournament.HandicapMaxNine);

            currentRound.ResetBoardNumbers();
            _refreshCurrentRound();

            if (result.Rematches.Count > 0)
                _showPairingWarning?.Invoke($"Hráči ktorý už spolu hrali:\n" + string.Join("\n",
                    result.Rematches.Select(r => $"{r.P1.Player.FullName} - {r.P2.Player.FullName}"
                    + $" (už hrali v kole {string.Join(", ", r.PreviousRounds.Select(i => i + 1))})")));
        }
        catch (Exception ex)
        {
            HandlePairingError(ex);
        }
    }

    private static string GetRematchConfirmationMessage(List<Player> players, Player? byePlayer)
    {
        List<Player> playersToPair = [.. players];
        if (byePlayer is not null
            && playersToPair.Count % 2 == 1
            && !playersToPair.Contains(byePlayer))
        {
            playersToPair.Add(byePlayer);
        }

        return playersToPair.Count == 2
            ? $"Hráči {playersToPair[0].FullName} a {playersToPair[1].FullName} už proti sebe hrali!\nNapriek tomu ich spárovať?"
            : "Párovanie bez opakovania zápasov nie je možné.\nNapriek tomu vylosovať párovanie?";
    }

    /// <summary>
    /// Opens the pairing window for the selected pairing and refreshes the view when it closes.
    /// </summary>
    [RelayCommand]
    private void EditSelectedPairing()
    {
        if (SelectedPairing is null) return;
        _dialogService.ShowPairingDialog(SelectedPairing);
        _refreshCurrentRound();
    }

    /// <summary>
    /// Swaps black and white in the selected pairing. BYE pairings are not changed.
    /// </summary>
    [RelayCommand]
    private void SwapColors()
    {
        if (SelectedPairing is not { } pairing || !pairing.SwapColorsCommand.CanExecute(null))
            return;

        pairing.SwapColorsCommand.Execute(null);
        _refreshCurrentRound();
    }

    /// <summary>
    /// Sets the result of <paramref name="pairing"/> to the next value in the result cycle.
    /// </summary>
    /// <param name="pairing">The pairing to change. BYE pairings are ignored.</param>
    [RelayCommand(CanExecute = nameof(CanEditPairingResult))]
    private void EditPairingResult(PairingViewModel? pairing)
    {
        if (!CanEditPairingResult(pairing) || pairing is null) return;

        pairing.SetResult(Utils.Next(pairing.Pairing.Result));
        _refreshCurrentRound();
    }

    /// <summary>
    /// Removes all pairings of the current round.
    /// </summary>
    [RelayCommand]
    private void DropPairings()
    {
        Tournament tournament = _tournamentState.Tournament;
        Round round = tournament.Rounds[tournament.CurrentRound];
        foreach (Pairing p in round.Pairings.ToList())
            round.RemovePairing(p);

        round.ResetBoardNumbers();
        _refreshCurrentRound();
    }

    /// <summary>
    /// Deletes the selected pairing.
    /// </summary>
    [RelayCommand]
    private void DeleteSelectedPairing()
    {
        if (SelectedPairing is not null)
            DeletePairingViewModel(SelectedPairing);
    }

    /// <summary>
    /// Removes the pairing from the current round and renumbers the boards.
    /// </summary>
    /// <param name="pairing">
    /// The pairing to remove. Nothing happens if it is not in the current round.
    /// </param>
    private void DeletePairingViewModel(PairingViewModel pairing)
    {
        Tournament tournament = _tournamentState.Tournament;
        Round round = tournament.Rounds[tournament.CurrentRound];
        (bool removed, _) = round.RemovePairing(pairing.Pairing);
        if (!removed) return;

        round.ResetBoardNumbers();
        _refreshCurrentRound();
    }

    /// <summary>Determines whether the result of <paramref name="pairing"/> can be changed.</summary>
    /// <param name="pairing">The pairing to check.</param>
    /// <returns>
    /// <see langword="true"/> if <paramref name="pairing"/> is not <see langword="null"/> and neither player is the BYE player.
    /// </returns>
    private static bool CanEditPairingResult(PairingViewModel? pairing) =>
        pairing is { IsByePairing: false };

    /// <summary>
    /// Handles <see cref="PairingViewModel.DeletePairingRequested"/> by deleting the pairing that raised it.
    /// </summary>
    /// <param name="sender">The pairing view model.</param>
    /// <param name="args">Not used.</param>
    private void OnSelectedPairingDelete(object? sender, EventArgs args)
    {
        if (sender is PairingViewModel pairing)
            DeletePairingViewModel(pairing);
    }

    /// <summary>
    /// Unsubscribes from all pairing view models and clears the list.
    /// </summary>
    private void ClearPairingViewModels()
    {
        foreach (PairingViewModel pairing in _pairings)
            pairing.DeletePairingRequested -= OnSelectedPairingDelete;

        _pairings.Clear();
    }

    /// <summary>
    /// Logs an unexpected pairing error and shows it to the user.
    /// </summary>
    /// <param name="ex">
    /// The exception thrown by the pairing generator.
    /// </param>
    private void HandlePairingError(Exception ex)
    {
        Trace.TraceError("Pairing generation failed: {0}", ex);
        _showPairingError("Pri vytváraní párovania nastala neočakávaná chyba.\n\n" + ex.Message);
    }
}
