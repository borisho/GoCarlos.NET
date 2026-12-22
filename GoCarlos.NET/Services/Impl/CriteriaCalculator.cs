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
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Services.Api;
using System;
using System.Collections.Generic;
using System.Linq;

namespace GoCarlos.NET.Services.Impl;

/// <summary>
/// Calculates McMahon scores, tie-break criteria and player places.
/// </summary>
public sealed class CriteriaCalculator : ICriteriaCalculator
{
    public void Calculate(Tournament tournament, sbyte roundNumber)
    {
        ArgumentNullException.ThrowIfNull(tournament);

        if (tournament.AutomaticTopGroupBar)
        {
            decimal topBar = AutomaticTopGroupBar.Calculate(tournament.BottomGroupBar, tournament.Players);
            _ = topBar + 1m + tournament.SuperGroupGap; 
            tournament.TopGroupBar = topBar;
        }

        if (roundNumber < 1)
        {
            foreach (Player player in tournament.Players)
            {
                player.Points = 0m;
                player.Score = StartScore(tournament, player);
                player.ScoreX = StartScore(tournament, player);
                player.SOS = 0m;
                player.SOSOS = 0m;
                player.SODOS = 0m;
            }
        }
        else
        {
            foreach (Player player in tournament.Players)
            {
                decimal score = StartScore(tournament, player) + GetResults(player, roundNumber);

                player.Points = GetPoints(player, roundNumber);
                player.Score = score / 1.000m;
                player.ScoreX = StartScore(tournament, player) + player.Points;
                player.SOS = 0m;
                player.SOSOS = 0m;
                player.SODOS = 0m;
            }

            foreach (Player player in tournament.Players)
            {
                for (sbyte i = 0; i < roundNumber; i++)
                {
                    if (player.Opponents.TryGetValue(i, out Player? opponent))
                    {
                        Pairing pairing = player.Pairings[i];
                        decimal pairingResult = pairing.GetPairingResult(player);

                        player.SOS += opponent.Score;
                        player.SODOS += opponent.Score * pairingResult;
                    }
                    else
                    {
                        player.SOS += StartScore(tournament, player);
                    }
                }

                player.SOS /= 1.000m;
                player.SODOS /= 1.000m;
            }

            foreach (Player player in tournament.Players)
            {
                for (sbyte i = 0; i < roundNumber; i++)
                {
                    if (player.Opponents.TryGetValue(i, out Player? opponent))
                    {
                        player.SOSOS += opponent.SOS;
                    }
                    else
                    {
                        player.SOSOS += player.SOS;
                    }
                }

                player.SOSOS /= 1.000m;
            }
        }

        AssignPlaces(tournament);
    }

    private static decimal StartScore(Tournament tournament, Player player)
    {
        decimal getScore(int score)
        {
            if (score > tournament.TopGroupBar)
            {
                return tournament.TopGroupBar;
            }

            if (score < tournament.BottomGroupBar)
            {
                return tournament.BottomGroupBar;
            }

            return score;
        }

        return player.Group switch
        {
            Group.SuperGroup => tournament.TopGroupBar + 1m + tournament.SuperGroupGap,
            Group.TopGroup => tournament.TopGroupBar + 1m,
            Group.Default => getScore(player.StartScore),
            _ => 0m,
        };
    }

    private static decimal CalculateTopBar(Tournament tournament) => tournament.Players
        .Where(player => player.Group == Group.Default)
        .Select(player => player.StartScore)
        .DefaultIfEmpty(0)
        .Max();

    private static decimal GetPoints(Player player, sbyte roundNumber)
    {
        decimal points = 0m;

        for (sbyte i = 0; i < roundNumber; i++)
        {
            if (player.Pairings.TryGetValue(i, out Pairing? pairing))
            {
                points += pairing.GetPairingResult(player);
            }
        }

        return points;
    }

    private static decimal GetResults(Player player, sbyte roundNumber)
    {
        decimal points = 0m;

        for (sbyte i = 0; i < roundNumber; i++)
        {
            if (player.Pairings.TryGetValue(i, out Pairing? pairing))
            {
                points += pairing.GetPairingResult(player);
            }
            else
            {
                points += 0.5m;
            }
        }

        return points;
    }

    private static void AssignPlaces(Tournament tournament)
    {
        List<Player> orderedList = [.. Utils.GetOrderedPlayerList(
            tournament.CriteriaSettings,
            tournament.Players,
            tournament.CountCurrentRound)];

        Player? previous = null;

        for (int i = 0; i < orderedList.Count; i++)
        {
            Player player = orderedList[i];
            player.Place = i + 1;
            player.SharedPlace = previous is not null
                && Utils.IsPlayerPlaceShared(
                    tournament.CriteriaSettings,
                    previous,
                    player,
                    tournament.CountCurrentRound);
            previous = player;
        }
    }
}
