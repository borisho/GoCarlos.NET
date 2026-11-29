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

public class Round(sbyte roundNumber) : IEquatable<Round?>
{
    [JsonProperty] public sbyte RoundNumber { get => roundNumber; }
    public HashSet<Player> Players { get; set; } = [];
    public HashSet<Player> UnpairedPlayers { get; set; } = [];
    public List<Pairing> Pairings { get; set; } = [];

    public void AddPlayer(Player player)
    {
        player.RoundsPlaying.Add(roundNumber);

        if (!Players.Add(player))
        {
            Debug.WriteLine($"INFO: Player {player.FullName} is already part of round {roundNumber}.");
            return;
        }
        
        if (!player.Pairings.ContainsKey(roundNumber))
            UnpairedPlayers.Add(player);
    }

    public void RemovePlayer(Player player)
    {
        player.RoundsPlaying.Remove(roundNumber);

        Pairing? pairing = Pairings.FirstOrDefault(p => p.IsPlayerPaired(player));

        if (pairing is not null)
        {
            RemovePairingAndRefreshBoard(pairing);
        }

        Players.Remove(player);
        UnpairedPlayers.Remove(player);
    }

    private Pairing AddPairing(Player black, Player white, int handicap, string comment)
    {
        black.Opponents.Add(roundNumber, white);
        white.Opponents.Add(roundNumber, black);

        // Update balancers
        black.ColorBalancer[roundNumber] = -1;

        if (white.Group == Group.Bye) black.ByeBalancer++;
        else
        {
            white.ColorBalancer[roundNumber] = 1;
            AdjustPairingBalancer(black, white, roundNumber);
        }

        Pairing pairing = new(black, white, handicap, comment, roundNumber);

        Pairings.Add(pairing);
        black.Pairings.Add(roundNumber, pairing);
        white.Pairings.Add(roundNumber, pairing);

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

        else if (p1.Score == p2.Score)
        {
            return;
        }

        else
        {
            p1.PairingBalancer[roundNumber] = 1;
            p2.PairingBalancer[roundNumber] = -1;
        }
    }

    public Pairing? AddPairing(Player p1, Player p2, int handicapReduction, bool handicapBasedMm, bool handicapMaxNine)
    {
        if (p1.Equals(p2))
        {
            Debug.WriteLine("A player cannot be paired against themselves.");
            return null;
        }

        if (!Players.Contains(p1) || (p2.Group != Group.Bye && !Players.Contains(p2)))
        {
            Debug.WriteLine($"The first player and any non-BYE opponent must be in round {roundNumber} before they can be paired.");
            return null;
        }

        if (!UnpairedPlayers.Contains(p1)
            || (p2.Group != Group.Bye && !UnpairedPlayers.Contains(p2))
            || p1.Pairings.ContainsKey(roundNumber)
            || p2.Pairings.ContainsKey(roundNumber))
        {
            Debug.WriteLine($"A player is already paired in round {roundNumber}, or the pairing is invalid.");
            return null;
        }

        if (p2.Group == Group.Bye)
        {
            if (p2.Opponents.ContainsKey(roundNumber))
            {
                Debug.WriteLine($"BYE player has already been paired in round {roundNumber}.");
                return null;
            }

            var pairing = AddPairing(p1, p2, 0, "BYE");
            pairing.Result = Result.BLACK_WON;
            return pairing;
        }

        int handicap = CalculateHandicap(p1, p2, handicapReduction, handicapBasedMm, handicapMaxNine);

        if (handicap > 0)
        {
            if (GetHandicapGrade(p1, handicapBasedMm) > GetHandicapGrade(p2, handicapBasedMm))
            {
                return AddPairing(p2, p1, handicap, "");
            }

            else
            {
                return AddPairing(p1, p2, handicap, "");
            }
        }

        else
        {
            int p1cb = p1.ColorBalancer.Sum(x => x.Value);
            int p2cb = p2.ColorBalancer.Sum(x => x.Value);
            int cmp = p1cb.CompareTo(p2cb);

            if (cmp > 0)
            {
                return AddPairing(p1, p2, handicap, "");
            }

            else if (cmp == 0)
            {
                int val = Utils.Random.Next(2);
                if (val == 0) return AddPairing(p1, p2, handicap, "");
                else return AddPairing(p2, p1, handicap, "");
            }

            else
            {
                return AddPairing(p2, p1, handicap, "");
            }
        }
    }

    public (bool, int) RemovePairing(Pairing pairing)
    {
        if (Pairings.Contains(pairing))
        {
            int tmpBoardNumber = pairing.BoardNumber;

            Player black = pairing.Black;
            Player white = pairing.White;

            black.Pairings.Remove(roundNumber);
            black.Opponents.Remove(roundNumber);
            UnpairedPlayers.Add(black);

            // Reset balancers
            black.PairingBalancer[roundNumber] = 0;
            white.PairingBalancer[roundNumber] = 0;
            black.ColorBalancer[roundNumber] = 0;
            white.ColorBalancer[roundNumber] = 0;

            white.Pairings.Remove(roundNumber);
            white.Opponents.Remove(roundNumber);

            if (white.Group == Group.Bye)
            {
                black.ByeBalancer--;
            }
            else
            {
                UnpairedPlayers.Add(white);
            }

            Pairings.Remove(pairing);

            return (true, tmpBoardNumber);
        }

        return (false, -1);
    }

    private bool RemovePairingAndRefreshBoard(Pairing pairing)
    {
        (bool removed, int removedBoardNumber) = RemovePairing(pairing);

        if (removed)
        {
            foreach (Pairing remainingPairing in Pairings)
            {
                if (remainingPairing.BoardNumber > removedBoardNumber)
                    remainingPairing.BoardNumber--;
            }

            return true;
        }

        return false;
    }

    public override bool Equals(object? obj)
    {
        return obj is Round round &&
               roundNumber == round.RoundNumber;
    }
    public bool Equals(Round? other)
    {
        return other is not null &&
            other.RoundNumber == roundNumber;
    }
    public override int GetHashCode()
    {
        return HashCode.Combine(roundNumber);
    }
    public static bool operator ==(Round? left, Round? right)
    {
        return EqualityComparer<Round>.Default.Equals(left, right);
    }
    public static bool operator !=(Round? left, Round? right)
    {
        return !(left == right);
    }
    public override string? ToString()
    {
        return string.Format("Round {0}", roundNumber);
    }
}
