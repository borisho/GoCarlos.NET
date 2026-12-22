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
using GoCarlos.NET.Models.Egd;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Services.Impl;
using GoCarlos.NET.ViewModels;
using System.Windows;

namespace GoCarlos.NET.Tests.ViewModels;

public class PairingListViewModelTests
{
    // Collection refresh

    [Fact]
    public void RefreshCollection_RebuildsPairingsAndUnpairedPlayers()
    {
        TournamentState state = new(new Tournament(2));
        PairingListViewModel viewModel = CreateViewModel(state);

        Player black = CreatePlayer("Alice", "Black");
        Player white = CreatePlayer("Bob", "White");
        state.Tournament.Players.Add(black);
        state.Tournament.Players.Add(white);
        state.Tournament.Rounds[0].AddPlayer(black);
        state.Tournament.Rounds[0].AddPlayer(white);
        state.Tournament.Rounds[0].AddPairing(black, white, 0, true, false);

        viewModel.RefreshCollection(state.Tournament.Rounds[0]);

        PairingViewModel pairing = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());
        Assert.True(ReferenceEquals(black, pairing.Pairing.Black) || ReferenceEquals(white, pairing.Pairing.Black));
        Assert.Empty(viewModel.UnpairedPlayers.Cast<PlayerViewModel>());

        state.Tournament.Rounds[0].RemovePairing(pairing.Pairing);
        viewModel.RefreshCollection(state.Tournament.Rounds[0]);

        Assert.Empty(viewModel.PairingData.Cast<PairingViewModel>());
        Assert.Equal(2, viewModel.UnpairedPlayers.Cast<PlayerViewModel>().Count());
    }

    [Fact]
    public void RefreshAfterTournamentReplacement_RebuildsCollections()
    {
        TournamentState state = new(new Tournament(2));
        PairingListViewModel viewModel = CreateViewModel(state);

        Player black = CreatePlayer("Alice", "Black");
        Player white = CreatePlayer("Bob", "White");
        Tournament replacement = new(2);
        replacement.Players.Add(black);
        replacement.Players.Add(white);
        replacement.Rounds[0].AddPlayer(black);
        replacement.Rounds[0].AddPlayer(white);
        replacement.Rounds[0].AddPairing(black, white, 0, true, false);

        state.Replace(replacement);
        viewModel.RefreshCollection(replacement.Rounds[0]);

        Assert.Same(replacement, state.Tournament);
        Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());
    }

    // Pairing generation

    [Fact]
    public void MakePairingSelection_UsesSelectedPlayers()
    {
        TournamentState state = new(new Tournament(2));
        PairingListViewModel viewModel = CreateViewModel(state);

        Player black = CreatePlayer("Alice", "Black");
        Player white = CreatePlayer("Bob", "White");
        state.Tournament.Rounds[0].AddPlayer(black);
        state.Tournament.Rounds[0].AddPlayer(white);
        viewModel.RefreshCollection(state.Tournament.Rounds[0]);

        List<PlayerViewModel> selection = [.. viewModel.UnpairedPlayers.Cast<PlayerViewModel>()];

        viewModel.MakePairingSelectionCommand.Execute(selection);

        Assert.Single(state.Tournament.Rounds[0].Pairings);
    }

    [Fact]
    public void MakePairings_RematchConfirmed_PairsAndShowsRematchWarning()
    {
        Tournament tournament = new(2);
        TournamentState state = new(tournament);
        List<string> warnings = [];
        int confirmationCount = 0;
        string? confirmationMessage = null;
        string? confirmationTitle = null;
        PairingListViewModel viewModel = CreateViewModel(
            state,
            showPairingWarning: warnings.Add,
            confirm: (message, title) =>
            {
                confirmationCount++;
                confirmationMessage = message;
                confirmationTitle = title;
                return true;
            });

        Player black = CreatePlayer("Alice", "Black");
        Player white = CreatePlayer("Bob", "White");
        tournament.Rounds[0].AddPlayer(black);
        tournament.Rounds[0].AddPlayer(white);
        Assert.NotNull(tournament.Rounds[0].AddPairing(black, white, 0, true, false));
        tournament.Rounds[1].AddPlayer(black);
        tournament.Rounds[1].AddPlayer(white);
        tournament.CurrentRound = 1;
        viewModel.RefreshCollection(tournament.Rounds[1]);

        viewModel.MakePairingsCommand.Execute(null);

        Assert.Equal(1, confirmationCount);
        Assert.Equal("Hráči Black Alice a White Bob už proti sebe hrali!\nNapriek tomu ich spárovať?", confirmationMessage);
        Assert.Equal("Kolízia pri párovaní!", confirmationTitle);
        Assert.Single(tournament.Rounds[1].Pairings);
        string warning = Assert.Single(warnings);
        Assert.StartsWith("Hráči ktorý už spolu hrali:", warning);
        Assert.Contains("Black Alice", warning);
        Assert.Contains("White Bob", warning);
        Assert.Contains("(už hrali v kole 1)", warning);
    }

    [Fact]
    public void MakePairings_RematchDeclined_DoesNotPairOrShowErrors()
    {
        Tournament tournament = new(2);
        TournamentState state = new(tournament);
        List<string> errors = [];
        List<string> warnings = [];
        int confirmationCount = 0;
        PairingListViewModel viewModel = CreateViewModel(
            state,
            errors.Add,
            warnings.Add,
            (_, _) =>
            {
                confirmationCount++;
                return false;
            });

        Player black = CreatePlayer("Alice", "Black");
        Player white = CreatePlayer("Bob", "White");
        tournament.Rounds[0].AddPlayer(black);
        tournament.Rounds[0].AddPlayer(white);
        Assert.NotNull(tournament.Rounds[0].AddPairing(black, white, 0, true, false));
        tournament.Rounds[1].AddPlayer(black);
        tournament.Rounds[1].AddPlayer(white);
        tournament.CurrentRound = 1;
        viewModel.RefreshCollection(tournament.Rounds[1]);

        viewModel.MakePairingsCommand.Execute(null);

        Assert.Equal(1, confirmationCount);
        Assert.Empty(tournament.Rounds[1].Pairings);
        Assert.Empty(errors);
        Assert.Empty(warnings);
    }

    [Fact]
    public void MakePairings_NoRematches_ShowsNoWarning()
    {
        Tournament tournament = new(2);
        TournamentState state = new(tournament);
        List<string> warnings = [];
        int confirmationCount = 0;
        PairingListViewModel viewModel = CreateViewModel(
            state,
            showPairingWarning: warnings.Add,
            confirm: (_, _) => { confirmationCount++; return true; });

        Player[] players = [CreatePlayer("A", "A"), CreatePlayer("B", "B"), CreatePlayer("C", "C"), CreatePlayer("D", "D")];
        foreach (Player player in players)
        {
            tournament.Rounds[0].AddPlayer(player);
            tournament.Rounds[1].AddPlayer(player);
        }
        Assert.NotNull(tournament.Rounds[0].AddPairing(players[0], players[1], 0, true, false));
        Assert.NotNull(tournament.Rounds[0].AddPairing(players[2], players[3], 0, true, false));
        tournament.CurrentRound = 1;
        viewModel.RefreshCollection(tournament.Rounds[1]);

        viewModel.MakePairingsCommand.Execute(null);

        Assert.Equal(2, tournament.Rounds[1].Pairings.Count);
        Assert.Equal(0, confirmationCount);
        Assert.Empty(warnings);
    }

    [Fact]
    public void MakePairingSelection_OddSelectionWithByeAlreadyAssigned_ShowsErrorAndPairsNothing()
    {
        TournamentState state = new(new(2));
        List<string> errors = [];
        PairingListViewModel viewModel = CreateViewModel(state, errors.Add);

        Round round = state.Tournament.Rounds[0];
        Player byeOwner = CreatePlayer("Zoe", "Bye");
        Player[] players = [CreatePlayer("Alice", "A"), CreatePlayer("Bob", "B"), CreatePlayer("Carl", "C")];
        round.AddPlayer(byeOwner);
        foreach (Player player in players) round.AddPlayer(player);
        Assert.NotNull(round.AddPairing(byeOwner, state.Tournament.ByePlayer, 0, true, false));
        viewModel.RefreshCollection(round);

        viewModel.MakePairingSelectionCommand.Execute(
            viewModel.UnpairedPlayers.Cast<PlayerViewModel>().ToList());

        Assert.Single(round.Pairings);
        Assert.Equal(3, round.UnpairedPlayers.Count);
        Assert.Contains("Niektorý hráč už pauzuje v tomto kole!", Assert.Single(errors));
    }

    [Fact]
    public void DropPairings_RemovesPairingsAndRestoresUnpairedPlayers()
    {
        TournamentState state = new(new Tournament(2));
        PairingListViewModel viewModel = CreateViewModel(state);

        Player black = CreatePlayer("Alice", "Black");
        Player white = CreatePlayer("Bob", "White");
        state.Tournament.Rounds[0].AddPlayer(black);
        state.Tournament.Rounds[0].AddPlayer(white);
        Pairing pairing = Assert.IsType<Pairing>(
            state.Tournament.Rounds[0].AddPairing(black, white, 0, true, false));
        viewModel.RefreshCollection(state.Tournament.Rounds[0]);
        viewModel.SelectedPairing = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());

        viewModel.DropPairingsCommand.Execute(null);

        Assert.Empty(state.Tournament.Rounds[0].Pairings);
        Assert.Empty(viewModel.PairingData.Cast<PairingViewModel>());
        Assert.Null(viewModel.SelectedPairing);
        Assert.Equal(2, viewModel.UnpairedPlayers.Cast<PlayerViewModel>().Count());
        Assert.Contains(pairing.Black, viewModel.UnpairedPlayers.Cast<PlayerViewModel>().Select(p => p.Player));
        Assert.Contains(pairing.White, viewModel.UnpairedPlayers.Cast<PlayerViewModel>().Select(p => p.Player));
    }

    // Selected pairing actions

    [Fact]
    public void SwapColors_ByePairing_KeepsByeWhiteSoRemovalStaysConsistent()
    {
        TournamentState state = new(new Tournament(2));
        PairingListViewModel viewModel = CreateViewModel(state);

        Player player = CreatePlayer("Alice", "Black");
        Player bye = state.Tournament.ByePlayer;
        Round round = state.Tournament.Rounds[0];
        round.AddPlayer(player);
        Pairing pairing = Assert.IsType<Pairing>(round.AddPairing(player, bye, 0, true, false));
        viewModel.RefreshCollection(round);
        viewModel.SelectedPairing = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());

        Assert.Equal(Visibility.Collapsed, viewModel.SelectedPairingIsBye);

        viewModel.SwapColorsCommand.Execute(null);

        Assert.Same(player, pairing.Black);
        Assert.Same(bye, pairing.White);
        Assert.Equal(1, player.ByeBalancer);

        viewModel.DeleteSelectedPairingCommand.Execute(null);

        Assert.Empty(round.Pairings);
        Assert.Equal(0, player.ByeBalancer);
        Assert.Contains(player, round.UnpairedPlayers);
        Assert.DoesNotContain(bye, round.UnpairedPlayers);
    }

    [Fact]
    public void EditPairingResult_CyclesResultAndKeepsSelection()
    {
        TournamentState state = new(new Tournament(2));
        PairingListViewModel viewModel = CreateViewModel(state);

        Player black = CreatePlayer("Alice", "Black");
        Player white = CreatePlayer("Bob", "White");
        state.Tournament.Rounds[0].AddPlayer(black);
        state.Tournament.Rounds[0].AddPlayer(white);
        state.Tournament.Rounds[0].AddPairing(black, white, 0, true, false);
        viewModel.RefreshCollection(state.Tournament.Rounds[0]);
        PairingViewModel pairing = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());
        viewModel.SelectedPairing = pairing;

        viewModel.EditPairingResultCommand.Execute(pairing);

        Assert.Equal(Result.BLACK_WON, pairing.Pairing.Result);
        Assert.NotSame(pairing, viewModel.SelectedPairing);
        Assert.Same(pairing.Pairing, viewModel.SelectedPairing?.Pairing);
        Assert.True(viewModel.EditPairingResultCommand.CanExecute(viewModel.SelectedPairing));

        viewModel.SelectedPairing = null;

        Assert.True(viewModel.EditPairingResultCommand.CanExecute(pairing));
    }

    [Fact]
    public void EditPairingResult_NullOrByePairing_CannotExecute()
    {
        TournamentState state = new(new Tournament(2));
        PairingListViewModel viewModel = CreateViewModel(state);

        Assert.False(viewModel.EditPairingResultCommand.CanExecute(null));

        Player black = CreatePlayer("Alice", "Black");
        Player bye = new() { Group = Group.Bye };
        PairingViewModel byeViewModel = new(new Pairing(black, bye, 0, string.Empty, 0));

        Assert.False(viewModel.EditPairingResultCommand.CanExecute(byeViewModel));

        viewModel.EditPairingResultCommand.Execute(byeViewModel);

        Assert.Equal(Result.NONE, byeViewModel.Pairing.Result);
    }

    [Fact]
    public void EditSelectedPairingCommand_UsesRefreshedViewModelForEachDialog()
    {
        TournamentState state = new(new Tournament(2));
        TestDialogService dialogService = new();
        PairingListViewModel viewModel = CreateViewModel(state, dialogService: dialogService);
        Player black = CreatePlayer("Alice", "Black");
        Player white = CreatePlayer("Bob", "White");
        state.Tournament.Rounds[0].AddPlayer(black);
        state.Tournament.Rounds[0].AddPlayer(white);
        Pairing pairing = Assert.IsType<Pairing>(state.Tournament.Rounds[0].AddPairing(black, white, 0, true, false));
        viewModel.RefreshCollection(state.Tournament.Rounds[0]);
        viewModel.SelectedPairing = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());

        viewModel.EditSelectedPairingCommand.Execute(null);
        Assert.NotSame(dialogService.PairingViewModels[0], viewModel.SelectedPairing);
        viewModel.EditSelectedPairingCommand.Execute(null);

        Assert.Equal(2, dialogService.PairingViewModels.Count);
        Assert.NotSame(dialogService.PairingViewModels[0], dialogService.PairingViewModels[1]);
        Assert.Same(pairing, dialogService.PairingViewModels[0].Pairing);
        Assert.Same(pairing, dialogService.PairingViewModels[1].Pairing);
    }

    // Deleting pairings

    [Fact]
    public void DeleteSelectedPairing_RestoresBothUnpairedPlayers()
    {
        TournamentState state = new(new Tournament(2));
        PairingListViewModel viewModel = CreateViewModel(state);

        Player black = CreatePlayer("Alice", "Black");
        Player white = CreatePlayer("Bob", "White");
        state.Tournament.Rounds[0].AddPlayer(black);
        state.Tournament.Rounds[0].AddPlayer(white);
        state.Tournament.Rounds[0].AddPairing(black, white, 0, true, false);
        viewModel.RefreshCollection(state.Tournament.Rounds[0]);
        viewModel.SelectedPairing = Assert.Single(viewModel.PairingData.Cast<PairingViewModel>());

        viewModel.DeleteSelectedPairingCommand.Execute(null);

        Assert.Empty(state.Tournament.Rounds[0].Pairings);
        Assert.Empty(viewModel.PairingData.Cast<PairingViewModel>());
        Assert.Null(viewModel.SelectedPairing);
        Assert.Equal(2, viewModel.UnpairedPlayers.Cast<PlayerViewModel>().Count());
    }

    // Helpers

    private static PairingListViewModel CreateViewModel(
        TournamentState state,
        Action<string>? showPairingError = null,
        Action<string>? showPairingWarning = null,
        Func<string, string, bool>? confirm = null,
        TestDialogService? dialogService = null)
    {
        PairingListViewModel? viewModel = null;
        TestDialogService service = dialogService ?? new();

        viewModel = new(state, new PairingService(), service,
            () => viewModel!.RefreshCollection(state.Tournament.Rounds[state.Tournament.CurrentRound]),
            showPairingError ?? (_ => { }),
            confirm ?? ((_, _) => false),
            showPairingWarning);

        return viewModel;
    }

    private static Player CreatePlayer(string name, string lastName)
        => new(new EGD_Data
        {
            Name = name,
            Last_Name = lastName,
            Grade = "1d",
            Gor = "2100",
        }, 2);
}
