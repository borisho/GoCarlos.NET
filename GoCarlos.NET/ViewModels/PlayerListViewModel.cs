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
using GoCarlos.NET.Models.Egd;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Services.Api;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;

namespace GoCarlos.NET.ViewModels;

/// <summary>
/// View model for the tournament player list, including adding, editing, deleting and grouping players.
/// </summary>
/// <remarks>
/// The collection mirrors <see cref="ITournamentState.Tournament"/> and is sorted by place.
/// Changes made to the current round are reported through the refresh callback.
/// </remarks>
public sealed partial class PlayerListViewModel : ObservableObject
{
    /// <summary>The view-model collection shown in the player data view.</summary>
    private readonly ObservableCollection<PlayerViewModel> _players = [];

    /// <summary>The shared tournament state.</summary>
    private readonly ITournamentState _tournamentState;

    /// <summary>The dialog service used to open player windows.</summary>
    private readonly IDialogService _dialogService;

    /// <summary>The notification service used by player and EGD operations.</summary>
    private readonly INotificationService _notificationService;

    /// <summary>The dialog service used to select a player from EGD search results.</summary>
    private readonly IEgdSelectionDialogService _selectionDialogService;

    /// <summary>The EGD service used by the player window.</summary>
    private readonly IEgdService _egdService;

    /// <summary>Callback that refreshes the current round after player changes.</summary>
    private readonly Action _refreshCurrentRound;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayerListViewModel"/> class.
    /// </summary>
    /// <param name="state">The shared tournament state.</param>
    /// <param name="dialogService">Opens add/edit player windows.</param>
    /// <param name="notificationService">Shows player and EGD notifications.</param>
    /// <param name="selectionDialogService">Shows the EGD player-selection dialog.</param>
    /// <param name="egdService">Searches the EGD database.</param>
    /// <param name="refresh">Refreshes the current round after player changes.</param>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    public PlayerListViewModel(
        ITournamentState state,
        IDialogService dialogService,
        INotificationService notificationService,
        IEgdSelectionDialogService selectionDialogService,
        IEgdService egdService,
        Action refresh)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(refresh);
        ArgumentNullException.ThrowIfNull(dialogService);
        ArgumentNullException.ThrowIfNull(notificationService);
        ArgumentNullException.ThrowIfNull(selectionDialogService);
        ArgumentNullException.ThrowIfNull(egdService);

        _tournamentState = state;
        _dialogService = dialogService;
        _refreshCurrentRound = refresh;
        _notificationService = notificationService;
        _selectionDialogService = selectionDialogService;
        _egdService = egdService;

        PlayerData = CollectionViewSource.GetDefaultView(_players);
        PlayerData.SortDescriptions.Add(
            new SortDescription(nameof(PlayerViewModel.Place), ListSortDirection.Ascending));

        Reload();
    }

    /// <summary>Gets the sorted collection view of player view models.</summary>
    public ICollectionView PlayerData { get; }

    /// <summary>Gets or sets the selected player, or <see langword="null"/> if no player is selected.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSuitableToDelete))]
    [NotifyCanExecuteChangedFor(nameof(EditSelectedPlayerCommand), nameof(DeleteSelectedPlayerCommand))]
    public partial PlayerViewModel? SelectedPlayer { get; set; }

    /// <summary>
    /// Gets whether the selected player supports deletion visibility.
    /// It is visible when no player is selected or the selected player has no pairings.
    /// </summary>
    public Visibility IsSuitableToDelete => SelectedPlayer is null || CanDeleteSelectedPlayer()
        ? Visibility.Visible
        : Visibility.Collapsed;

    /// <summary>Gets the number of player view models in the collection.</summary>
    public int Count => _players.Count;

    /// <summary>Gets the player view models currently in the collection.</summary>
    public IEnumerable<PlayerViewModel> Players => _players;

    /// <summary>Clears the collection and removes the current selection.</summary>
    public void Clear()
    {
        SelectedPlayer = null;
        _players.Clear();
    }

    /// <summary>Clears and rebuilds the collection from the tournament state.</summary>
    /// <remarks>Use this after the tournament itself has been replaced.</remarks>
    public void Reload()
    {
        Clear();

        foreach (Player player in _tournamentState.Tournament.Players)
            _players.Add(new(_tournamentState, player));

        PlayerData.Refresh();
    }

    /// <summary>
    /// Updates each player view model for the tournament's current round and refreshes the collection view.
    /// </summary>
    public void RefreshCollection()
    {
        foreach (PlayerViewModel player in _players)
        {
            sbyte currentRound = _tournamentState.Tournament.CurrentRound;
            if (player.CurrentRound == currentRound)
                player.Refresh();
            else
                player.CurrentRound = currentRound;
        }

        PlayerData.Refresh();
    }

    /// <summary>
    /// Adds a player to every valid round selected in <see cref="Player.RoundsPlaying"/> and to the tournament.
    /// </summary>
    /// <param name="player">The player to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="player"/> is <see langword="null"/>.</exception>
    /// <remarks>Negative round numbers and round numbers outside the tournament are ignored.</remarks>
    public void AddPlayer(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);

        foreach (sbyte roundIndex in player.RoundsPlaying)
        {
            if (roundIndex < 0 || roundIndex >= _tournamentState.Tournament.NumberOfRounds)
                continue;

            if (roundIndex >= _tournamentState.Tournament.Rounds.Count)
                continue;

            _tournamentState.Tournament.Rounds[roundIndex].AddPlayer(player);
        }

        _tournamentState.Tournament.Players.Add(player);
        _players.Add(new(_tournamentState, player));
    }

    /// <summary>
    /// Opens the player-add window. When <paramref name="param"/> is <see langword="true"/>, it starts in add-one-more mode.
    /// </summary>
    /// <param name="param">Optional mode value for the add-player window.</param>
    [RelayCommand]
    private void AddPlayerWindow(bool? param)
    {
        bool addOneMore = param ?? false;

        PlayerWindowViewModel viewModel = new(
            null,
            _tournamentState.Tournament.NumberOfRounds,
            addOneMore,
            _notificationService,
            _selectionDialogService,
            _egdService)
        {
            TryAddPlayer = player =>
            {
                AddPlayer(player);
                _refreshCurrentRound();

                return true;
            }
        };

        _dialogService.ShowPlayerDialog(viewModel, "Pridať hráča", false);
    }

    /// <summary>Opens the selected player in a modal edit window.</summary>
    [RelayCommand(CanExecute = nameof(CanEditSelectedPlayer))]
    private void EditSelectedPlayer()
    {
        if (!CanEditSelectedPlayer())
            return;

        PlayerViewModel selectedPlayer = SelectedPlayer!;
        Tournament tournament = _tournamentState.Tournament;
        sbyte numberOfRounds = tournament.NumberOfRounds;
        PlayerWindowViewModel viewModel = new(
            selectedPlayer,
            numberOfRounds,
            false,
            _notificationService,
            _selectionDialogService,
            _egdService)
        {
            TryEditPlayer = editedPlayer =>
            {
                if (!ReferenceEquals(_tournamentState.Tournament, tournament)
                    || tournament.NumberOfRounds != numberOfRounds
                    || !tournament.Players.Exists(player => ReferenceEquals(player, selectedPlayer.Player)))
                {
                    _notificationService.ShowError("Turnaj alebo hráč sa zmenil. " +
                        "Zatvorte okno a otvorte úpravu hráča znova.");
                    return false;
                }

                selectedPlayer.ApplyEdit(editedPlayer, tournament);
                _refreshCurrentRound();
                return true;
            }
        };

        _dialogService.ShowPlayerDialog(viewModel, selectedPlayer.FullName, true);
    }

    /// <summary>Deletes the selected player if it is not used in a pairing.</summary>
    /// <remarks>When removed, the selection is cleared and the current round is refreshed.</remarks>
    [RelayCommand(CanExecute = nameof(CanDeleteSelectedPlayer))]
    private void DeleteSelectedPlayer()
    {
        if (!CanDeleteSelectedPlayer())
            return;

        PlayerViewModel selectedPlayer = SelectedPlayer!;
        if (!_tournamentState.Tournament.RemovePlayer(selectedPlayer.Player))
            return;

        SelectedPlayer = null;
        _players.Remove(selectedPlayer);
        _refreshCurrentRound();
    }

    /// <summary>Generates and adds the requested number of random players.</summary>
    /// <param name="number">The number of players to generate. Values less than or equal to zero are ignored.</param>
    [RelayCommand]
    private void GeneratePlayers(int number)
    {
        if (number <= 0)
            return;

        List<string> clubs =
        [
            "Kosi", "Brat", "Vlky", "Brno", "Prah",
            "Pres", "Rozn", "SoIm", "ProG", "kVag",
        ];

        List<string> countryCode =
        [
            "SK", "CZ", "DE", "HU", "PL",
            "RS", "UA", "RU", "RO", "BG",
        ];

        List<Player> players = [];

        for (int i = 0; i < number; i++)
        {
            EGD_Data data = new()
            {
                Club = clubs[Utils.Random.Next(clubs.Count)],
                Country_Code = countryCode[Utils.Random.Next(countryCode.Count)],
                Name = Utils.Random.NextInt64(100000, 1000000).ToString(),
                Last_Name = Utils.Random.NextInt64(100000, 1000000).ToString(),
                Grade = Utils.GetGrade(Utils.Random.Next(38)),
            };

            players.Add(new(data, _tournamentState.Tournament.NumberOfRounds));
        }

        AddPlayerBatch(players);
        _refreshCurrentRound();
    }

    /// <summary>Changes the selected player's group to the next valid non-BYE group.</summary>
    /// <remarks>Nothing happens if no player is selected or the selected player is the BYE player.</remarks>
    [RelayCommand]
    private void EditPlayerGroup()
    {
        if (SelectedPlayer is null || SelectedPlayer.Player.Group == Group.Bye)
            return;

        Group newGroup = Utils.Next(SelectedPlayer.GroupColor);
        SelectedPlayer.GroupColor = newGroup == Group.Bye
            ? Utils.Next(newGroup)
            : newGroup;

        _refreshCurrentRound();
    }

    /// <summary>Adds several players to the tournament and its player collection.</summary>
    /// <param name="players">The players to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="players"/> is <see langword="null"/>.</exception>
    private void AddPlayerBatch(IEnumerable<Player> players)
    {
        ArgumentNullException.ThrowIfNull(players);

        foreach (Player player in players)
            AddPlayer(player);
    }

    /// <summary>Determines whether <see cref="EditSelectedPlayerCommand"/> can run.</summary>
    /// <returns><see langword="true"/> if a player is selected.</returns>
    public bool CanEditSelectedPlayer() => SelectedPlayer is not null;

    /// <summary>Determines whether <see cref="DeleteSelectedPlayerCommand"/> can run.</summary>
    /// <returns><see langword="true"/> if a player is selected and has no pairings.</returns>
    private bool CanDeleteSelectedPlayer() => SelectedPlayer is not null
        && SelectedPlayer.Player.Pairings.Count == 0;
}
