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
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;

namespace GoCarlos.NET.ViewModels;

public sealed partial class PlayerListViewModel : ObservableObject
{
    private readonly ObservableCollection<PlayerViewModel> _players = [];
    private readonly ITournamentState _tournamentState;
    private readonly IDialogService _dialogService;
    private readonly Action _refreshCurrentRound;

    public PlayerListViewModel(ITournamentState state, Action refresh)
        : this(state, new WpfDialogService(), refresh)
    {
    }

    public PlayerListViewModel(ITournamentState state, IDialogService service, Action refresh)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(refresh);
        ArgumentNullException.ThrowIfNull(service);

        _tournamentState = state;
        _dialogService = service;
        _refreshCurrentRound = refresh;

        PlayerData = CollectionViewSource.GetDefaultView(_players);
        PlayerData.SortDescriptions.Add(new SortDescription(nameof(PlayerViewModel.Place), ListSortDirection.Ascending));

        _tournamentState.TournamentChanged += OnTournamentChanged;
        Reload();
    }

    public ICollectionView PlayerData { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSuitableToDelete))]
    [NotifyCanExecuteChangedFor(nameof(EditSelectedPlayerCommand), nameof(DeleteSelectedPlayerCommand))]
    public partial PlayerViewModel? SelectedPlayer { get; set; }

    public Visibility IsSuitableToDelete => SelectedPlayer is null || CanDeleteSelectedPlayer()
        ? Visibility.Visible : Visibility.Collapsed;

    public int Count => _players.Count;

    public IEnumerable<PlayerViewModel> Players => _players;

    public void Clear()
    {
        SelectedPlayer = null;
        _players.Clear();
    }

    public void Reload()
    {
        Clear();
        foreach (Player player in _tournamentState.Tournament.Players)
            _players.Add(new(_tournamentState, player));

        PlayerData.Refresh();
    }

    public void RefreshCollection()
    {
        foreach (PlayerViewModel player in _players)
            player.CurrentRound = _tournamentState.Tournament.CurrentRound;

        PlayerData.Refresh();
    }

    public void AddPlayer(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);

        foreach (sbyte roundIndex in player.RoundsPlaying)
        {
            if (roundIndex < 0 || roundIndex >= _tournamentState.Tournament.NumberOfRounds)
                continue;

            if (roundIndex >= _tournamentState.Tournament.Rounds.Count) continue;

            _tournamentState.Tournament.Rounds[roundIndex].AddPlayer(player);
        }

        _tournamentState.Tournament.Players.Add(player);
        _players.Add(new(_tournamentState, player));
    }

    private void AddPlayerBatch(IEnumerable<Player> players)
    {
        ArgumentNullException.ThrowIfNull(players);

        foreach (Player player in players)
            AddPlayer(player);
    }

    [RelayCommand]
    private void AddPlayerWindow(bool? param)
    {
        bool addOneMore = param ?? false;

        PlayerWindowViewModel viewModel = new(null,
            _tournamentState.Tournament.NumberOfRounds, addOneMore)
        {
            TryAddPlayer = player =>
            {
                AddPlayer(player);
                _refreshCurrentRound();

                if (addOneMore) AddPlayerWindowCommand.Execute(true);

                return true;
            }
        };

        _dialogService.ShowPlayerDialog(viewModel, "Pridať hráča", false);
    }

    [RelayCommand(CanExecute = nameof(CanEditSelectedPlayer))]
    private void EditSelectedPlayer()
    {
        if (!CanEditSelectedPlayer()) return;

        PlayerViewModel selectedPlayer = SelectedPlayer!;
        PlayerWindowViewModel viewModel = new(selectedPlayer,
            _tournamentState.Tournament.NumberOfRounds, false)
        {
            TryEditPlayer = editedPlayer =>
            {
                selectedPlayer.ApplyEdit(editedPlayer);
                _refreshCurrentRound();
                return true;
            }
        };

        _dialogService.ShowPlayerDialog(viewModel, selectedPlayer.FullName, true);
    }

    public bool CanEditSelectedPlayer() => SelectedPlayer is not null;

    [RelayCommand(CanExecute = nameof(CanDeleteSelectedPlayer))]
    private void DeleteSelectedPlayer()
    {
        if (!CanDeleteSelectedPlayer()) return;

        PlayerViewModel selectedPlayer = SelectedPlayer!;
        if (!_tournamentState.Tournament.RemovePlayer(selectedPlayer.Player)) return;

        SelectedPlayer = null;
        _players.Remove(selectedPlayer);
        _refreshCurrentRound();
    }

    private bool CanDeleteSelectedPlayer() => SelectedPlayer is not null
        && SelectedPlayer.Player.Pairings.Count == 0;

    [RelayCommand]
    private void GeneratePlayers(int number)
    {
        if (number <= 0) return;

        List<string> clubs =
        [
            "Kosi","Brat","Vlky","Brno","Prah",
            "Pres","Rozn","SoIm","ProG","kVag",
        ];
        List<string> countryCode =
        [
            "SK","CZ","DE","HU","PL",
            "RS","UA","RU","RO","BG",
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

            players.Add(new(data, _tournamentState.Tournament.NumberOfRounds));
        }

        AddPlayerBatch(players);
        _refreshCurrentRound();
    }

    private void OnTournamentChanged(object? sender, TournamentChangedEventArgs e) => Reload();

    [RelayCommand]
    private void EditPlayerGroup()
    {
        if (SelectedPlayer is null || SelectedPlayer.Player.Group == Group.Bye) return;

        Group newGroup = Utils.Next(SelectedPlayer.GroupColor);
        SelectedPlayer.GroupColor = newGroup == Group.Bye ? Utils.Next(newGroup) : newGroup;
        _refreshCurrentRound();
    }
}
