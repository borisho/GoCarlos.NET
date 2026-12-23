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

namespace GoCarlos.NET.Tests.ViewModels;

public class PlayerListViewModelTests
{
    // Collection mutations

    [Fact]
    public void AddPlayer_AddsToTournamentRoundsAndCollection()
    {
        TournamentState state = new(new Tournament(3));
        PlayerListViewModel viewModel = CreateViewModel(state);
        Player player = CreatePlayer("Alice", "Player", 3);

        viewModel.AddPlayer(player);

        Assert.Contains(player, state.Tournament.Players);
        Assert.Single(viewModel.Players);
        Assert.Contains(viewModel.Players, p => ReferenceEquals(p.Player, player));
        Assert.All(state.Tournament.Rounds, r => Assert.Contains(player, r.Players));
    }

    [Fact]
    public void AddPlayer_InvalidRoundNumbers_Ignored()
    {
        TournamentState state = new(new Tournament(2));
        PlayerListViewModel viewModel = CreateViewModel(state);
        Player player = CreatePlayer("Alice", "Player", 2);
        player.RoundsPlaying.Add(-1);
        player.RoundsPlaying.Add(2);

        viewModel.AddPlayer(player);

        Assert.Contains(player, state.Tournament.Players);
        Assert.Contains(player, state.Tournament.Rounds[0].Players);
        Assert.Contains(player, state.Tournament.Rounds[1].Players);
    }

    [Fact]
    public void GeneratePlayers_AddsRequestedCount()
    {
        TournamentState state = new(new Tournament(2));
        PlayerListViewModel viewModel = CreateViewModel(state);

        viewModel.GeneratePlayersCommand.Execute(3);

        Assert.Equal(3, viewModel.Count);
        Assert.Equal(3, state.Tournament.Players.Count);
    }

    [Fact]
    public void AddPlayerWindowCommand_CreatesFreshDialogViewModelEachTime()
    {
        TournamentState state = new(new Tournament(2));
        TestDialogService dialogService = new();
        PlayerListViewModel viewModel = CreateViewModel(state, dialogService: dialogService);

        viewModel.AddPlayerWindowCommand.Execute(false);
        dialogService.PlayerWindowViewModels[0].Data.Name = "First dialog";
        viewModel.AddPlayerWindowCommand.Execute(false);

        Assert.Equal(2, dialogService.PlayerWindowViewModels.Count);
        Assert.NotSame(dialogService.PlayerWindowViewModels[0], dialogService.PlayerWindowViewModels[1]);
        Assert.NotSame(dialogService.PlayerWindowViewModels[0].Data, dialogService.PlayerWindowViewModels[1].Data);
        Assert.NotEqual("First dialog", dialogService.PlayerWindowViewModels[1].Data.Name);
    }

    [Fact]
    public void EditSelectedPlayerCommand_CreatesFreshDialogViewModelEachTime()
    {
        TournamentState state = new(new Tournament(2));
        TestDialogService dialogService = new();
        PlayerListViewModel viewModel = CreateViewModel(state, dialogService: dialogService);
        viewModel.AddPlayer(CreatePlayer("Alice", "Player", 2));
        viewModel.SelectedPlayer = Assert.Single(viewModel.Players);

        viewModel.EditSelectedPlayerCommand.Execute(null);
        dialogService.PlayerWindowViewModels[0].Data.Name = "Changed only in first dialog";
        viewModel.EditSelectedPlayerCommand.Execute(null);

        Assert.Equal(2, dialogService.PlayerWindowViewModels.Count);
        Assert.NotSame(dialogService.PlayerWindowViewModels[0], dialogService.PlayerWindowViewModels[1]);
        Assert.NotSame(dialogService.PlayerWindowViewModels[0].Data, dialogService.PlayerWindowViewModels[1].Data);
        Assert.Equal("Alice", dialogService.PlayerWindowViewModels[1].Data.Name);
    }

    [Fact]
    public void EditSelectedPlayer_AfterTournamentReplacement_RejectsEditWithoutMutatingEitherTournament()
    {
        Tournament original = new(2);
        TournamentState state = new(original);
        TestDialogService dialogs = new();
        TestNotificationService notifications = new();
        int refreshes = 0;
        PlayerListViewModel viewModel = CreateViewModel(state, () => refreshes++, dialogs, notifications);
        Player oldPlayer = CreatePlayer("Alice", "Player", 2);
        viewModel.AddPlayer(oldPlayer);
        viewModel.SelectedPlayer = Assert.Single(viewModel.Players);
        viewModel.EditSelectedPlayerCommand.Execute(null);
        PlayerWindowViewModel editor = Assert.Single(dialogs.PlayerWindowViewModels);
        editor.Data.Name = "Changed";
        editor.RoundSelections[0].IsSelected = false;
        int closeRequests = 0;
        editor.CloseRequested += (_, _) => closeRequests++;

        Tournament replacement = new(2);
        Player replacementPlayer = CreatePlayer("Bob", "Player", 2);
        replacement.Players.Add(replacementPlayer);
        foreach (Round round in replacement.Rounds)
            round.AddPlayer(replacementPlayer);
        state.Replace(replacement);

        editor.EditPlayerCommand.Execute(null);

        Assert.Single(notifications.Errors);
        Assert.Equal(0, closeRequests);
        Assert.Equal(0, refreshes);
        Assert.Equal("Alice", oldPlayer.Data.Name);
        Assert.All(original.Rounds, round => Assert.Contains(oldPlayer, round.Players));
        Assert.Same(replacementPlayer, Assert.Single(replacement.Players));
        Assert.All(replacement.Rounds, round => Assert.Same(replacementPlayer, Assert.Single(round.Players)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EditSelectedPlayer_WhenPlayerRemovedOrRoundCountChanged_RejectsEdit(bool removePlayer)
    {
        Tournament tournament = new(2);
        TournamentState state = new(tournament);
        TestDialogService dialogs = new();
        TestNotificationService notifications = new();
        int refreshes = 0;
        PlayerListViewModel viewModel = CreateViewModel(state, () => refreshes++, dialogs, notifications);
        Player player = CreatePlayer("Alice", "Player", 2);
        viewModel.AddPlayer(player);
        viewModel.SelectedPlayer = Assert.Single(viewModel.Players);
        viewModel.EditSelectedPlayerCommand.Execute(null);
        PlayerWindowViewModel editor = Assert.Single(dialogs.PlayerWindowViewModels);
        editor.Data.Name = "Changed";
        int closeRequests = 0;
        editor.CloseRequested += (_, _) => closeRequests++;

        if (removePlayer)
            Assert.True(tournament.RemovePlayer(player));
        else
            tournament.NumberOfRounds = 3;

        editor.EditPlayerCommand.Execute(null);

        Assert.Single(notifications.Errors);
        Assert.Equal(0, closeRequests);
        Assert.Equal(0, refreshes);
        Assert.Equal("Alice", player.Data.Name);
        Assert.All(tournament.Rounds, round => Assert.Equal(!removePlayer, round.Players.Contains(player)));
    }

    [Fact]
    public void EditSelectedPlayer_WhenTournamentUnchanged_AppliesEditAndCloses()
    {
        Tournament tournament = new(2);
        TournamentState state = new(tournament);
        TestDialogService dialogs = new();
        TestNotificationService notifications = new();
        int refreshes = 0;
        PlayerListViewModel viewModel = CreateViewModel(state, () => refreshes++, dialogs, notifications);
        Player player = CreatePlayer("Alice", "Player", 2);
        viewModel.AddPlayer(player);
        viewModel.SelectedPlayer = Assert.Single(viewModel.Players);
        viewModel.EditSelectedPlayerCommand.Execute(null);
        PlayerWindowViewModel editor = Assert.Single(dialogs.PlayerWindowViewModels);
        editor.Data.Name = "Changed";
        editor.RoundSelections[0].IsSelected = false;
        int closeRequests = 0;
        editor.CloseRequested += (_, _) => closeRequests++;

        editor.EditPlayerCommand.Execute(null);

        Assert.Empty(notifications.Errors);
        Assert.Equal(1, closeRequests);
        Assert.Equal(1, refreshes);
        Assert.Equal("Changed", player.Data.Name);
        Assert.DoesNotContain(player, tournament.Rounds[0].Players);
        Assert.Contains(player, tournament.Rounds[1].Players);
    }

    [Fact]
    public void Clear_ClearsSelectionAndPlayerData()
    {
        TournamentState state = new(new Tournament(2));
        PlayerListViewModel viewModel = CreateViewModel(state);
        viewModel.AddPlayer(CreatePlayer("Alice", "Player", 2));
        viewModel.SelectedPlayer = viewModel.Players.Single();

        viewModel.Clear();

        Assert.Null(viewModel.SelectedPlayer);
        Assert.Empty(viewModel.Players);
        Assert.Empty(viewModel.PlayerData.Cast<PlayerViewModel>());
    }

    // Deleting players

    [Fact]
    public void DeleteSelectedPlayer_UnpairedPlayer_RemovesPlayerAndClearsSelection()
    {
        TournamentState state = new(new Tournament(2));
        PlayerListViewModel viewModel = CreateViewModel(state);
        Player player = CreatePlayer("Alice", "Player", 2);
        viewModel.AddPlayer(player);
        viewModel.SelectedPlayer = viewModel.Players.Single();

        viewModel.DeleteSelectedPlayerCommand.Execute(null);

        Assert.Null(viewModel.SelectedPlayer);
        Assert.DoesNotContain(player, state.Tournament.Players);
        Assert.Empty(viewModel.Players);
    }

    [Fact]
    public void DeleteSelectedPlayer_PairedPlayer_CannotExecute()
    {
        TournamentState state = new(new Tournament(2));
        PlayerListViewModel viewModel = CreateViewModel(state);
        Player black = CreatePlayer("Alice", "Player", 2);
        Player white = CreatePlayer("Bob", "Player", 2);
        viewModel.AddPlayer(black);
        viewModel.AddPlayer(white);
        state.Tournament.Rounds[0].AddPairing(black, white, 0, true, false);
        viewModel.SelectedPlayer = viewModel.Players.Single(p => ReferenceEquals(p.Player, black));

        Assert.False(viewModel.DeleteSelectedPlayerCommand.CanExecute(null));
    }

    [Fact]
    public void DeleteSelectedPlayer_PairingUpdatesCanExecuteNotification()
    {
        TournamentState state = new(new Tournament(2));
        PlayerListViewModel viewModel = CreateViewModel(state);
        viewModel.GeneratePlayersCommand.Execute(2);

        int canExecuteChanged = 0;
        viewModel.DeleteSelectedPlayerCommand.CanExecuteChanged += (_, _) => canExecuteChanged++;

        viewModel.SelectedPlayer = viewModel.Players.First();
        state.Tournament.Rounds[0].AddPairing(
            viewModel.Players.ElementAt(0).Player,
            viewModel.Players.ElementAt(1).Player,
            0,
            true,
            false);

        Assert.True(canExecuteChanged > 0);
        Assert.False(viewModel.DeleteSelectedPlayerCommand.CanExecute(null));
    }

    // Selection and replacement

    [Fact]
    public void SelectedPlayer_RaisesPropertyChanged()
    {
        TournamentState state = new(new Tournament(2));
        PlayerListViewModel viewModel = CreateViewModel(state);
        viewModel.AddPlayer(CreatePlayer("Alice", "Player", 2));

        List<string?> propertyNames = [];
        viewModel.PropertyChanged += (_, e) => propertyNames.Add(e.PropertyName);

        viewModel.SelectedPlayer = viewModel.Players.Single();

        Assert.Contains(nameof(PlayerListViewModel.SelectedPlayer), propertyNames);
        Assert.Contains(nameof(PlayerListViewModel.IsSuitableToDelete), propertyNames);
    }

    [Fact]
    public void ReloadAfterTournamentReplacement_ReloadsPlayerCollection()
    {
        TournamentState state = new(new Tournament(2));
        PlayerListViewModel viewModel = CreateViewModel(state);
        viewModel.GeneratePlayersCommand.Execute(2);

        Tournament replacement = new(3);
        Player replacementPlayer = CreatePlayer("Carol", "Player", 3);
        replacement.Players.Add(replacementPlayer);

        foreach (Round round in replacement.Rounds)
            round.AddPlayer(replacementPlayer);

        state.Replace(replacement);
        viewModel.Reload();

        Assert.Same(replacement, state.Tournament);
        PlayerViewModel replacementViewModel = Assert.Single(viewModel.Players);
        Assert.Same(replacementPlayer, replacementViewModel.Player);
    }

    // Round and group updates

    [Fact]
    public void RefreshCollection_UpdatesCurrentRoundAndPlayerData()
    {
        TournamentState state = new(new Tournament(2));
        PlayerListViewModel viewModel = CreateViewModel(state);
        Player player = CreatePlayer("Alice", "Player", 2);
        viewModel.AddPlayer(player);

        state.Tournament.CurrentRound = 2;
        viewModel.RefreshCollection();

        Assert.Equal(2, viewModel.Players.Single().CurrentRound);
    }

    [Fact]
    public void EditPlayerGroup_UpdatesSelectedPlayerAndRefreshesRound()
    {
        int refreshCount = 0;
        TournamentState state = new(new Tournament(2));
        PlayerListViewModel viewModel = CreateViewModel(state, () => refreshCount++);
        Player player = CreatePlayer("Alice", "Player", 2);
        viewModel.AddPlayer(player);
        viewModel.SelectedPlayer = viewModel.Players.Single();

        viewModel.EditPlayerGroupCommand.Execute(null);

        Assert.NotEqual(Group.Default, player.Group);
        Assert.Equal(1, refreshCount);
    }

    // Helpers

    private static PlayerListViewModel CreateViewModel(
        TournamentState state,
        Action? action = null,
        TestDialogService? dialogService = null,
        TestNotificationService? notifications = null)
        => new(
            state,
            dialogService ?? new TestDialogService(),
            notifications ?? new TestNotificationService(),
            new TestEgdSelectionDialogService(),
            new TestEgdService(),
            action ?? (() => { }));

    private static Player CreatePlayer(string name, string lastName, sbyte rounds)
        => new(new EGD_Data
        {
            Name = name,
            Last_Name = lastName,
            Grade = "1d",
            Gor = "2100",
        }, rounds);
}
