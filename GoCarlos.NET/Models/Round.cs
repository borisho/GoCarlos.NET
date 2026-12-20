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

using GoCarlos.NET.Models.Enums;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

using static GoCarlos.NET.Models.Utils;

namespace GoCarlos.NET.Models;

[JsonObject(IsReference = false)]
public sealed class Round(sbyte roundIndex) : IEquatable<Round?>
{
    [JsonProperty]
    public sbyte RoundIndex => roundIndex;

    public HashSet<Player> Players { get; set; } = [];

    public HashSet<Player> UnpairedPlayers { get; set; } = [];

    public List<Pairing> Pairings { get; set; } = [];

    public void ResetBoardNumbers()
    {
        int boardNumber = 1;
        List<Pairing> orderedPairings = [.. Pairings
            .OrderBy(p => p.White.Group == Group.Bye)
            .ThenBy(p => Math.Min(p.Black.Place, p.White.Place))
            .ThenByDescending(p => Math.Max(p.Black.Rating, p.White.Rating))];

        foreach (Pairing pairing in orderedPairings)
        {
            pairing.BoardNumber = boardNumber;
            boardNumber++;
        }
    }

    public void AddPlayer(Player player)
    {
        player.RoundsPlaying.Add(roundIndex);

        if (!Players.Add(player))
        {
            Debug.WriteLine($"INFO: Player {player.FullName} is already part of round {roundIndex}.");
            return;
        }

        if (!player.Pairings.ContainsKey(roundIndex))
        {
            UnpairedPlayers.Add(player);
        }
    }

    public void RemovePlayer(Player player)
    {
        player.RoundsPlaying.Remove(roundIndex);

        Pairing? pairing = Pairings.FirstOrDefault(p => p.IsPlayerPaired(player));

        if (pairing is not null)
        {
            RemovePairingAndRefreshBoard(pairing);
        }

        Players.Remove(player);
        UnpairedPlayers.Remove(player);
    }

    public Pairing? AddPairing(
        Player p1,
        Player p2,
        int handicapReduction,
        bool handicapBasedMm,
        bool handicapMaxNine)
    {
        if (p1.Equals(p2))
        {
            Debug.WriteLine("A player cannot be paired against themselves.");
            return null;
        }

        if (!Players.Contains(p1) || (p2.Group != Group.Bye && !Players.Contains(p2)))
        {
            Debug.WriteLine(
                $"The first player and any non-BYE opponent must be in round {roundIndex} before they can be paired.");
            return null;
        }

        if (!UnpairedPlayers.Contains(p1)
            || (p2.Group != Group.Bye && !UnpairedPlayers.Contains(p2))
            || p1.Pairings.ContainsKey(roundIndex)
            || p2.Pairings.ContainsKey(roundIndex))
        {
            Debug.WriteLine($"A player is already paired in round {roundIndex}, or the pairing is invalid.");
            return null;
        }

        if (p2.Group == Group.Bye)
        {
            if (p2.Opponents.ContainsKey(roundIndex))
            {
                Debug.WriteLine($"BYE player has already been paired in round {roundIndex}.");
                return null;
            }

            var pairing = AddPairing(p1, p2, 0, "BYE");
            pairing.Result = Result.BLACK_WON;
            return pairing;
        }

        int handicap = CalculateHandicap(
            p1,
            p2,
            handicapReduction,
            handicapBasedMm,
            handicapMaxNine);

        if (handicap > 0)
        {
            return GetHandicapGrade(p1, handicapBasedMm) > GetHandicapGrade(p2, handicapBasedMm)
                ? AddPairing(p2, p1, handicap, "")
                : AddPairing(p1, p2, handicap, "");
        }

        int p1ColorBalancer = p1.ColorBalancer.Sum(entry => entry.Value);
        int p2ColorBalancer = p2.ColorBalancer.Sum(entry => entry.Value);
        int colorBalancerComparison = p1ColorBalancer.CompareTo(p2ColorBalancer);

        if (colorBalancerComparison > 0)
        {
            return AddPairing(p1, p2, handicap, "");
        }

        if (colorBalancerComparison < 0)
        {
            return AddPairing(p2, p1, handicap, "");
        }

        return Utils.Random.Next(2) == 0
            ? AddPairing(p1, p2, handicap, "")
            : AddPairing(p2, p1, handicap, "");
    }

    public (bool, int) RemovePairing(Pairing pairing)
    {
        if (!Pairings.Contains(pairing))
        {
            return (false, -1);
        }

        int removedBoardNumber = pairing.BoardNumber;
        Player black = pairing.Black;
        Player white = pairing.White;

        black.Pairings.Remove(roundIndex);
        black.Opponents.Remove(roundIndex);
        UnpairedPlayers.Add(black);

        black.PairingBalancer[roundIndex] = 0;
        white.PairingBalancer[roundIndex] = 0;
        black.ColorBalancer[roundIndex] = 0;
        white.ColorBalancer[roundIndex] = 0;

        white.Pairings.Remove(roundIndex);
        white.Opponents.Remove(roundIndex);

        if (white.Group == Group.Bye)
        {
            black.ByeBalancer--;
        }
        else
        {
            UnpairedPlayers.Add(white);
        }

        Pairings.Remove(pairing);

        return (true, removedBoardNumber);
    }

    private bool RemovePairingAndRefreshBoard(Pairing pairing)
    {
        (bool removed, int removedBoardNumber) = RemovePairing(pairing);

        if (!removed)
        {
            return false;
        }

        foreach (Pairing remainingPairing in Pairings)
        {
            if (remainingPairing.BoardNumber > removedBoardNumber)
            {
                remainingPairing.BoardNumber--;
            }
        }

        return true;
    }

    private Pairing AddPairing(Player black, Player white, int handicap, string comment)
    {
        black.Opponents.Add(roundIndex, white);
        white.Opponents.Add(roundIndex, black);

        black.ColorBalancer[roundIndex] = -1;
        if (white.Group == Group.Bye)
        {
            black.ByeBalancer++;
        }
        else
        {
            white.ColorBalancer[roundIndex] = 1;
            AdjustPairingBalancer(black, white, roundIndex);
        }

        Pairing pairing = new(black, white, handicap, comment, roundIndex);
        Pairings.Add(pairing);
        black.Pairings.Add(roundIndex, pairing);
        white.Pairings.Add(roundIndex, pairing);

        UnpairedPlayers.Remove(black);
        UnpairedPlayers.Remove(white);

        return pairing;
    }

    private static void AdjustPairingBalancer(Player p1, Player p2, sbyte roundNumber)
    {
        if (p1.Score > p2.Score)
        {
            p1.PairingBalancer[roundNumber] = -1;
            p2.PairingBalancer[roundNumber] = 1;
        }
        else if (p1.Score < p2.Score)
        {
            p1.PairingBalancer[roundNumber] = 1;
            p2.PairingBalancer[roundNumber] = -1;
        }
    }

    public override bool Equals(object? obj) => Equals(obj as Round);

    public bool Equals(Round? other) => other is not null && RoundIndex.Equals(other.RoundIndex);

    public override int GetHashCode() => RoundIndex.GetHashCode();

    public static bool operator ==(Round? left, Round? right)
        => EqualityComparer<Round>.Default.Equals(left, right);

    public static bool operator !=(Round? left, Round? right) => !(left == right);

    public override string? ToString() => $"Round {roundIndex}";
}
