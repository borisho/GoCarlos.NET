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
using System;
using System.Collections.Generic;

namespace GoCarlos.NET.ViewModels;

public sealed partial class PlayerViewModel(Tournament tournament, Player player)
    : ObservableObject, IEquatable<PlayerViewModel?>
{
    [ObservableProperty]
    public partial sbyte CurrentRound { get; set; } = tournament.CurrentRound;

    partial void OnCurrentRoundChanged(sbyte value)
    {
        Refresh();
    }

    internal Player Player => player;

    public int Place => player.Place;
    public string FullName => player.FullName;
    public string State => player.Data.Country_Code;
    public string Club => player.Data.Club;
    public string Grade => player.Grade;
    public int Gor => player.Rating;
    public bool SharedPlace => player.SharedPlace;
    public Group GroupColor
    {
        get => player.Group;
        set
        {
            if (player.Group == value) return;

            player.Group = value;
            OnPropertyChanged(nameof(GroupColor));
        }
    }

    internal bool IsPlayingRound(sbyte roundNumber) => player.RoundsPlaying.Contains(roundNumber);
    internal void Refresh() => OnPropertyChanged(string.Empty);
    internal void ApplyEdit(Player editedPlayer)
    {
        ArgumentNullException.ThrowIfNull(editedPlayer);
        ArgumentNullException.ThrowIfNull(editedPlayer.Data);

        player.Data = new EGD_Data(editedPlayer.Data);
        player.Grade = editedPlayer.Grade;
        player.Rating = editedPlayer.Rating;
        player.Group = editedPlayer.Group;

        player.RoundsPlaying.Clear();
        foreach (sbyte roundNumber in editedPlayer.RoundsPlaying)
            player.RoundsPlaying.Add(roundNumber);

        tournament.UpdatePlayerPlayingRounds(player);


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

            if (!tournament.CountCurrentRound) roundNumber--;

            return player.CalculateTotalPlayedWhite(roundNumber);
        }
    }
    public int PairingBalancer
    {
        get
        {
            sbyte roundNumber = CurrentRound;

            if (!tournament.CountCurrentRound) roundNumber--;

            return player.CalculatePairingBalancer(roundNumber);
        }
    }

    public decimal Points => player.Points;
    public decimal Score => player.Score;
    public decimal ScoreX => player.ScoreX;
    public decimal SOS => player.SOS;
    public decimal SOSOS => player.SOSOS;
    public decimal SODOS => player.SODOS;

    public string EGDPoints => ToEGD(player.Points);
    public string EGDScore => ToEGD(player.Score);
    public string EGDScoreX => ToEGD(player.ScoreX);
    public string EGDSOS => ToEGD(player.SOS);
    public string EGDSOSOS => ToEGD(player.SOSOS);
    public string EGDSODOS => ToEGD(player.SODOS);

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
        if (player.RoundsPlaying.Contains(roundNumber))
        {
            if (player.Pairings.TryGetValue(roundNumber, out Pairing? pairing))
            {
                return GetPairingResult(pairing);
            }
            return Utils.QUESTION_MARK;
        }
        return Utils.DASH;
    }

    private string GetPairingResult(Pairing pairing)
    {
        if (!player.Equals(pairing.Black) && !player.Equals(pairing.White))
            return Utils.EXCLAMATION_MARK;

        var isBlack = player.Equals(pairing.Black);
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

    internal EGD_Data EgdData => new(player.Data);

    public override bool Equals(object? obj) => Equals(obj as PlayerViewModel);
    public bool Equals(PlayerViewModel? other) => other is not null
        && EqualityComparer<Player>.Default.Equals(Player, other.Player);
    public override int GetHashCode() => player.GetHashCode();
    public static bool operator ==(PlayerViewModel? left, PlayerViewModel? right)
        => left is null ? right is null : left.Equals(right);
    public static bool operator !=(PlayerViewModel? left, PlayerViewModel? right)
        => !(left == right);
}