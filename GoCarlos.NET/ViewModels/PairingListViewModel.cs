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
using GoCarlos.NET.Pairings;
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.Services.Impl;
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

public sealed partial class PairingListViewModel : ObservableObject
{
    private readonly ITournamentState _tournamentState;
    private readonly IPairingService _pairingService;
    private readonly IDialogService _dialogService;

    private readonly Action _refreshCurrentRound;
    private readonly Action<string> _showPairingError;

    private readonly ObservableCollection<PairingViewModel> _pairings = [];
    private readonly ObservableCollection<PlayerViewModel> _unpairedPlayers = [];

    public PairingListViewModel(
        ITournamentState tournamentState,
        IPairingService pairingService,
        Action refreshCurrentRound,
        Action<string> showPairingError)
        : this(tournamentState,
              pairingService,
              new WpfDialogService(),
              refreshCurrentRound,
              showPairingError)
    {
    }

    public PairingListViewModel(
        ITournamentState tournamentState,
        IPairingService pairingService,
        IDialogService dialogService,
        Action refreshCurrentRound,
        Action<string> showPairingError)
    {
        ArgumentNullException.ThrowIfNull(tournamentState);
        ArgumentNullException.ThrowIfNull(pairingService);
        ArgumentNullException.ThrowIfNull(dialogService);
        ArgumentNullException.ThrowIfNull(refreshCurrentRound);
        ArgumentNullException.ThrowIfNull(showPairingError);

        _tournamentState = tournamentState;
        _pairingService = pairingService;
        _dialogService = dialogService;
        _refreshCurrentRound = refreshCurrentRound;
        _showPairingError = showPairingError;

        PairingData = CollectionViewSource.GetDefaultView(_pairings);
        PairingData.SortDescriptions.Add(new SortDescription(nameof(PairingViewModel.Board), ListSortDirection.Ascending));

        UnpairedPlayers = CollectionViewSource.GetDefaultView(_unpairedPlayers);
        UnpairedPlayers.SortDescriptions.Add(new SortDescription(nameof(PlayerViewModel.Score), ListSortDirection.Descending));
        UnpairedPlayers.SortDescriptions.Add(new SortDescription(nameof(PlayerViewModel.Gor), ListSortDirection.Descending));

        _tournamentState.TournamentChanged += OnTournamentChanged;
        RefreshCollection(_tournamentState.Tournament.Rounds[_tournamentState.Tournament.CurrentRound]);
    }

    public ICollectionView PairingData { get; }
    public ICollectionView UnpairedPlayers { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedPairing), nameof(SelectedPairingIsBye))]
    [NotifyCanExecuteChangedFor(nameof(EditPairingResultCommand))]
    public partial PairingViewModel? SelectedPairing { get; set; }

    public bool HasSelectedPairing => SelectedPairing is not null;
    public Visibility SelectedPairingIsBye => SelectedPairing is not null && SelectedPairing
        .Pairing.White.Group != Group.Bye ? Visibility.Visible : Visibility.Collapsed;
    public IEnumerable<PairingViewModel> Pairings => _pairings;

    public void Clear()
    {
        SelectedPairing = null;
        ClearPairingViewModels();
        _unpairedPlayers.Clear();
    }

    public void RefreshCollection(Round round)
    {
        ArgumentNullException.ThrowIfNull(round);

        Pairing? selectedPairing = SelectedPairing?.Pairing;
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

    [RelayCommand]
    private void MakeMsrPairings()
    {
        Tournament tournament = _tournamentState.Tournament;
        List<Player> players = [.. Utils.GetOrderedPlayerList(tournament.CriteriaSettings,
            [.. _unpairedPlayers.Select(pvm => pvm.Player)], tournament.CountCurrentRound)];

        // Add BYE player if ODD number of Players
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
            foreach ((PlayerWrapper P1, PlayerWrapper P2) in pairings)
                _ = currentRound.AddPairing(P1.Player, P2.Player, 9, true, true);

            tournament.ResetBoardNumbers();
            _refreshCurrentRound();
        }
        catch (Exception ex)
        {
            HandlePairingError(ex);
        }
    }

    [RelayCommand]
    private void MakePairings()
    {
        MakePairings([.. _unpairedPlayers.Select(pvm => pvm.Player)]);
    }

    [RelayCommand]
    private void DropPairings()
    {
        Tournament tournament = _tournamentState.Tournament;
        Round round = tournament.Rounds[tournament.CurrentRound];
        foreach (Pairing p in round.Pairings.ToList())
            round.RemovePairing(p);

        _refreshCurrentRound();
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

        Tournament tournament = _tournamentState.Tournament;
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

        List<Player> players = [.. Utils.GetOrderedPlayerList(tournament.CriteriaSettings,
            playersToPair, tournament.CountCurrentRound)];

        // Add BYE player if ODD number of Players
        if (players.Count % 2 == 1) players.Add(tournament.ByePlayer);

        try
        {
            PairingGenerationResult result = _pairingService.Generate(parameters, players);
            if (result.Status == PairingGenerationStatus.NoValidPairing)
            {
                _showPairingError("Nepodarilo sa vytvoriť párovanie pre zadaných hráčov!");
                return;
            }

            if (result.Status == PairingGenerationStatus.Cancelled) return;
            if (result.Pairings.Count == 0) return;

            foreach ((PlayerWrapper P1, PlayerWrapper P2) in result.Pairings)
                _ = currentRound.AddPairing(P1.Player, P2.Player,
                    tournament.HandicapReduction,
                    tournament.HandicapBasedMm,
                    tournament.HandicapMaxNine);

            tournament.ResetBoardNumbers();
            _refreshCurrentRound();
        }
        catch (Exception ex)
        {
            HandlePairingError(ex);
        }
    }

    [RelayCommand]
    private void EditSelectedPairing()
    {
        if (SelectedPairing is null) return;
        _dialogService.ShowPairingDialog(SelectedPairing);
        _refreshCurrentRound();
    }

    [RelayCommand]
    private void SwapColors()
    {
        SelectedPairing?.SwapColorsCommand.Execute(null);
        _refreshCurrentRound();
    }

    [RelayCommand(CanExecute = nameof(CanEditPairingResult))]
    private void EditPairingResult(PairingViewModel? pairing)
    {
        if (!CanEditPairingResult(pairing) || pairing is null) return;

        pairing.SetResult(Utils.Next(pairing.Pairing.Result));
        _refreshCurrentRound();
    }

    private static bool CanEditPairingResult(PairingViewModel? pairing)
    {
        return pairing is not null
            && pairing.Pairing.Black.Group != Group.Bye
            && pairing.Pairing.White.Group != Group.Bye;
    }

    [RelayCommand]
    private void DeleteSelectedPairing()
    {
        if (SelectedPairing is not null)
            DeletePairingViewModel(SelectedPairing);
    }

    private void DeletePairingViewModel(PairingViewModel pairing)
    {
        Tournament tournament = _tournamentState.Tournament;
        Round round = tournament.Rounds[tournament.CurrentRound];
        (bool removed, _) = round.RemovePairing(pairing.Pairing);
        if (!removed) return;

        tournament.ResetBoardNumbers();
        _refreshCurrentRound();
    }

    private void OnSelectedPairingDelete(object? sender, EventArgs args)
    {
        if (sender is PairingViewModel pairing)
            DeletePairingViewModel(pairing);
    }

    private void ClearPairingViewModels()
    {
        foreach (PairingViewModel pairing in _pairings)
            pairing.DeletePairingRequested -= OnSelectedPairingDelete;

        _pairings.Clear();
    }

    private void HandlePairingError(Exception ex)
    {
        Trace.TraceError("Pairing generation failed: {0}", ex);
        _showPairingError("Pri vytváraní párovania nastala neočakávaná chyba.\n\n" + ex.Message);
    }

    private void OnTournamentChanged(object? sender, TournamentChangedEventArgs e)
        => RefreshCollection(e.Current.Rounds[e.Current.CurrentRound]);
}
