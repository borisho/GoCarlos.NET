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

public partial class PlayerViewModel(Tournament tournament, Player player) : ObservableObject, IEquatable<PlayerViewModel?>
{
    private readonly Tournament tournament = tournament;
    private readonly Player player = player;

    [ObservableProperty]
    public partial sbyte CurrentRound { get; set; } = tournament.CurrentRound;

    partial void OnCurrentRoundChanged(sbyte value)
    {
        Refresh();
    }

    internal Player Player { get => player; }

    public int Place { get => player.Place; }
    public string FullName { get => player.FullName; }
    public string State { get => player.Data.Country_Code; }
    public string Club { get => player.Data.Club; }
    public string Grade { get => player.Grade; }
    public int Gor { get => player.Rating; }
    public bool SharedPlace { get => player.SharedPlace; }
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
    internal void ApplyExit(Player editedPlayer)
    {
        ArgumentNullException.ThrowIfNull(editedPlayer);

        player.Data = new EGD_Data(editedPlayer.Data);
        player.Grade = editedPlayer.Grade;
        player.Rating = editedPlayer.Rating;
        player.Group = editedPlayer.Group;

        player.RoundsPlaying.Clear();
        foreach (sbyte roundNumber in editedPlayer.RoundsPlaying)
            player.RoundsPlaying.Add(roundNumber);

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

    public decimal Points { get => player.Points; }
    public decimal Score { get => player.Score; }
    public decimal ScoreX { get => player.ScoreX; }
    public decimal SOS { get => player.SOS; }
    public decimal SOSOS { get => player.SOSOS; }
    public decimal SODOS { get => player.SODOS; }

    public string EGDPoints { get => ToEGD(player.Points); }
    public string EGDScore { get => ToEGD(player.Score); }
    public string EGDScoreX { get => ToEGD(player.ScoreX); }
    public string EGDSOS { get => ToEGD(player.SOS); }
    public string EGDSOSOS { get => ToEGD(player.SOSOS); }
    public string EGDSODOS { get => ToEGD(player.SODOS); }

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

            else
            {
                return Utils.QUESTION_MARK;
            }
        }

        else
        {
            return Utils.DASH;
        }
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

    public override bool Equals(object? obj)
    {
        return obj is PlayerViewModel pvm &&
            EqualityComparer<Player>.Default.Equals(player, pvm.player) &&
               CurrentRound == pvm.CurrentRound;
    }
    public bool Equals(PlayerViewModel? other)
    {
        return other is not null &&
               EqualityComparer<Player>.Default.Equals(player, other.player) &&
               CurrentRound == other.CurrentRound;
    }
    public override int GetHashCode()
    {
        return HashCode.Combine(player);
    }
    public static bool operator ==(PlayerViewModel? left, PlayerViewModel? right)
    {
        return EqualityComparer<PlayerViewModel>.Default.Equals(left, right);
    }
    public static bool operator !=(PlayerViewModel? left, PlayerViewModel? right)
    {
        return !(left == right);
    }

    internal EGD_Data EgdData => new(player.Data);
}