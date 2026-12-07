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
using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.Services.Impl;
using System;
using System.Collections.Generic;

namespace GoCarlos.NET.ViewModels;

public sealed partial class PlayerViewModel : ObservableObject, IEquatable<PlayerViewModel?>
{
    private readonly ITournamentState _tournamentState;
    private readonly Player _player;

    public PlayerViewModel(Tournament tournament, Player player)
        : this(new TournamentState(tournament), player)
    {
    }

    public PlayerViewModel(ITournamentState tournamentState, Player player)
    {
        ArgumentNullException.ThrowIfNull(tournamentState);
        ArgumentNullException.ThrowIfNull(player);

        _tournamentState = tournamentState;
        _player = player;
        CurrentRound = _tournamentState.Tournament.CurrentRound;
    }

    public ITournamentState TournamentState => _tournamentState;

    [ObservableProperty]
    public partial sbyte CurrentRound { get; set; }

    partial void OnCurrentRoundChanged(sbyte value)
    {
        Refresh();
    }

    internal Player Player => _player;

    public int Place => _player.Place;
    public string FullName => _player.FullName;
    public string State => _player.Data.Country_Code;
    public string Club => _player.Data.Club;
    public string Grade => _player.Grade;
    public int Gor => _player.Rating;
    public bool SharedPlace => _player.SharedPlace;
    public Group GroupColor
    {
        get => _player.Group;
        set
        {
            if (_player.Group == value) return;

            _player.Group = value;
            OnPropertyChanged(nameof(GroupColor));
        }
    }

    internal bool IsPlayingRound(sbyte roundNumber) => _player.RoundsPlaying.Contains(roundNumber);
    internal void Refresh() => OnPropertyChanged(string.Empty);
    internal void ApplyEdit(Player editedPlayer)
    {
        ArgumentNullException.ThrowIfNull(editedPlayer);
        ArgumentNullException.ThrowIfNull(editedPlayer.Data);

        _player.Data = new EGD_Data(editedPlayer.Data);
        _player.Grade = editedPlayer.Grade;
        _player.Rating = editedPlayer.Rating;
        _player.Group = editedPlayer.Group;

        _player.RoundsPlaying.Clear();
        foreach (sbyte roundNumber in editedPlayer.RoundsPlaying)
            _player.RoundsPlaying.Add(roundNumber);

        _tournamentState.Tournament.UpdatePlayerPlayingRounds(_player);

        Refresh();
    }

    public string R1 => RoundResult(0);
    public string R2 => RoundResult(1);
    public string R3 => RoundResult(2);
    public string R4 => RoundResult(3);
    public string R5 => RoundResult(4);
    public string R6 => RoundResult(5);
    public string R7 => RoundResult(6);
    public string R8 => RoundResult(7);
    public string R9 => RoundResult(8);
    public string R10 => RoundResult(9);
    public int NrW
    {
        get
        {
            sbyte roundNumber = CurrentRound;

            if (!_tournamentState.Tournament.CountCurrentRound) roundNumber--;

            return _player.CalculateTotalPlayedWhite(roundNumber);
        }
    }
    public int PairingBalancer
    {
        get
        {
            sbyte roundNumber = CurrentRound;

            if (!_tournamentState.Tournament.CountCurrentRound) roundNumber--;

            return _player.CalculatePairingBalancer(roundNumber);
        }
    }

    public decimal Points => _player.Points;
    public decimal Score => _player.Score;
    public decimal ScoreX => _player.ScoreX;
    public decimal SOS => _player.SOS;
    public decimal SOSOS => _player.SOSOS;
    public decimal SODOS => _player.SODOS;

    public string EGDPoints => ToEGD(_player.Points);
    public string EGDScore => ToEGD(_player.Score);
    public string EGDScoreX => ToEGD(_player.ScoreX);
    public string EGDSOS => ToEGD(_player.SOS);
    public string EGDSOSOS => ToEGD(_player.SOSOS);
    public string EGDSODOS => ToEGD(_player.SODOS);

    public string RoundResult(int roundIndex)
    {
        if (roundIndex is < 0 or > 9)
            throw new ArgumentOutOfRangeException(nameof(roundIndex), "Round index must be between 0 and 9.");
        return GetRoundResult((sbyte)roundIndex);
    }

    private static string ToEGD(decimal value) => value % 1 > 0
        ? Math.Floor(value).ToString() + Utils.EQUALS
        : Math.Floor(value).ToString();

    private string GetRoundResult(sbyte roundNumber)
    {
        if (_player.RoundsPlaying.Contains(roundNumber))
        {
            if (_player.Pairings.TryGetValue(roundNumber, out Pairing? pairing))
            {
                return GetPairingResult(pairing);
            }
            return Utils.QUESTION_MARK;
        }
        return Utils.DASH;
    }

    private string GetPairingResult(Pairing pairing)
    {
        if (!_player.Equals(pairing.Black) && !_player.Equals(pairing.White))
            return Utils.EXCLAMATION_MARK;

        var isBlack = _player.Equals(pairing.Black);
        var opponent = isBlack ? pairing.White : pairing.Black;
        var color = isBlack ? "b" : "w";

        var result = pairing.Result switch
        {
            Result.NONE => Utils.QUESTION_MARK,
            Result.BLACK_WON => isBlack ? Utils.PLUS : Utils.DASH,
            Result.WHITE_WON => isBlack ? Utils.DASH : Utils.PLUS,
            Result.DRAW => Utils.EQUALS,
            Result.BOTH_WON => Utils.PLUS,
            Result.BOTH_LOST => Utils.DASH,
            _ => Utils.QUESTION_MARK
        };

        return pairing.Handicap == 0
            ? $"{opponent.Place}{result}/{color}"
            : $"{opponent.Place}{result}/{color}{pairing.Handicap}";
    }

    internal EGD_Data EgdData => new(_player.Data);

    public override bool Equals(object? obj) => Equals(obj as PlayerViewModel);
    public bool Equals(PlayerViewModel? other) => other is not null
        && EqualityComparer<Player>.Default.Equals(Player, other.Player);
    public override int GetHashCode() => _player.GetHashCode();
    public static bool operator ==(PlayerViewModel? left, PlayerViewModel? right)
        => left is null ? right is null : left.Equals(right);
    public static bool operator !=(PlayerViewModel? left, PlayerViewModel? right)
        => !(left == right);
}