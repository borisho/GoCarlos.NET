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
using GoCarlos.NET.Pairings.Records;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using static GoCarlos.NET.Pairings.PairingDebugUtils;

namespace GoCarlos.NET.Pairings;

///<remarks>Not thread safe</remarks>
public static class Generator
{
    private static readonly HashSet<string> FailedOddGroups = [];
    private static Round? _round;

    private static bool _avoidSameCityPairing;
    private static bool _handicapBasedMm;
    private static bool _handicapMaxNine;
    private static int _handicapReduction;

    private static PairingMethod _topGroupPairingMethod;
    private static PairingMethod _pairingMethod;
    private static PairingMethod _additionMethod;

    private static Func<string, string, bool>? _confirmCollision;
    private static bool _allowRematches;

    /// <summary>
    /// Generates pairings for the supplied players using the specified pairing parameters.
    /// </summary>
    /// <param name="pp">The round and pairing options to use.</param>
    /// <param name="orderedPlayers">The players to pair, in pairing-priority order.</param>
    /// <param name="byePlayer">
    /// An optional bye player to add when <paramref name="orderedPlayers"/> has an odd count.
    /// The player is added only if not already present.
    /// </param>
    /// <param name="confirmCollision">
    /// An optional callback used when no pairing can be made without rematches. It receives a
    /// confirmation message and title; return <see langword="true"/> to retry with rematches
    /// allowed, or <see langword="false"/> to cancel generation.
    /// </param>
    /// <returns>
    /// The generation status and any pairings. The status indicates success, that no valid
    /// pairing could be made, that generation was cancelled, or that the bye player was
    /// already assigned in the round.
    /// </returns>
    /// <remarks>This method uses shared static state and is not thread-safe.</remarks>
    public static PairingGenerationResult Pair(
        PairParameters pp,
        List<Player> orderedPlayers,
        Player? byePlayer = null,
        Func<string, string, bool>? confirmCollision = null)
    {
        _confirmCollision = confirmCollision;

        if (orderedPlayers.Count == 0)
        {
            Debug.WriteLine("\nEmpty list no pairing is made");
            return PairingGenerationResult.NoValidPairing();
        }

        // Add the BYE player if the number of players is odd
        if (byePlayer is not null
            && orderedPlayers.Count % 2 == 1
            && !orderedPlayers.Contains(byePlayer))
        {
            // BYE can be paired only once per round
            if (byePlayer.Opponents.ContainsKey(pp.Round.RoundIndex))
            {
                Debug.WriteLine("\nBYE player is already paired in this round, no pairing is made");
                return PairingGenerationResult.ByeAlreadyAssigned();
            }

            orderedPlayers = [.. orderedPlayers, byePlayer];
        }

        // Set PairParameters to static fields
        // Not thread safe, use Generator class in a single thread context
        _round = pp.Round;
        _avoidSameCityPairing = pp.AvoidSameCityPairing;
        _handicapBasedMm = pp.HandicapBasedMm;
        _handicapMaxNine = pp.HandicapMaxNine;
        _handicapReduction = pp.HandicapReduction;
        _topGroupPairingMethod = pp.TopGroupPairingMethod;
        _pairingMethod = pp.PairingMethod;
        _additionMethod = pp.AdditionMethod;

        Debug.WriteLine("\nCurrentRound: " + _round.RoundIndex);
        Debug.WriteLine("\nPairingMethod: " + _pairingMethod);
        Debug.WriteLine("\nAdditionMethod: " + _additionMethod);

        // Attempt to pair with no rematches
        _allowRematches = false;
        PairingGenerationResult result = RunPairing(orderedPlayers);
        if (result.Status != PairingGenerationStatus.NoValidPairing || _confirmCollision is null)
            return result;

        // Ask the user wether repeated games are acceptable
        string message = orderedPlayers.Count == 2
            ? $"Hráči {orderedPlayers[0].FullName} a {orderedPlayers[1].FullName} už proti sebe hrali!\nNapriek tomu ich spárovať?"
            : "Párovanie bez opakovania zápasov nie je možné.\nNapriek tomu vylosovať párovanie?";
        if (!_confirmCollision(message, "Kolízia pri párovaní!"))
            return PairingGenerationResult.Cancelled();

        // Attemp to pair with allowed rematches
        _allowRematches = true;
        try
        {
            Debug.WriteLine("\nPairing with rematches allowed");
            return RunPairing(orderedPlayers);
        }
        finally
        {
            _allowRematches = false;
        }
    }

    private static PairingGenerationResult RunPairing(List<Player> orderedPlayers)
    {
        List<PlayerWrapper> players = [.. orderedPlayers.Select(p => new PlayerWrapper(p) {
            PairingBalancer = p.CalculatePairingBalancer(_round!.RoundIndex)
        })];
        Debug.WriteLine("\nOrdered players: ");
        PrintPlayers(players);

        FailedOddGroups.Clear();
        return MakePairing(players);
    }

    private static PairingGenerationResult MakePairing(List<PlayerWrapper> players)
    {
        List<Match> pairings = [];

        // Pairing algorithm
        while (true)
        {
            List<PlayerWrapper> notPaired = [.. players.Where(w => !w.IsPaired)];

            if (TryOptimizeOddGroup(pairings, notPaired)) continue;

            if (notPaired.Count == 0) break;
            PlayerWrapper wrapper = notPaired[0];

            Debug.WriteLine("\nOrdered players: ");
            PrintPlayers(players);

            Debug.WriteLine("\nMaking pairing for: ");
            PrintPlayer(wrapper.Player);

            List<PlayerWrapper> opponents = [.. notPaired
                .Where(w => !w.Equals(wrapper))
                .Where(w => !wrapper.TemporaryForbiddenPairing.Contains(w.Player))
                .Where(w => !wrapper.ForbiddenPairing.Contains(w.Player))];

            if (TryPairExactMatch(pairings, wrapper, opponents)) continue;
            if (TryPairCloseMatch(pairings, wrapper, opponents)) continue;
            if (TryPairNextAvailable(pairings, wrapper, opponents)) continue;
            if (_allowRematches && TryPairRematch(pairings, wrapper, notPaired)) continue;
            if (TryRemoveLastPairing(pairings, wrapper)) continue;

            return PairingGenerationResult.NoValidPairing();
        }

        return pairings.Count == 0
            ? PairingGenerationResult.NoValidPairing()
            : PairingGenerationResult.Succeeded(pairings, _round!.RoundIndex);
    }

    private static bool TryOptimizeOddGroup(
        List<Match> pairings,
        List<PlayerWrapper> pool)
    {
        List<PlayerWrapper>? group = TryGetGroupOrDefault(pool, 0);

        if (group is null || group.Count == 1 || group.Count % 2 == 0) return false;

        string key = string.Join(",", group.Select(w => w.Player.Guid).Order());
        if (FailedOddGroups.Contains(key)) return false;

        List<PlayerWrapper>? nextGroup = TryGetGroupOrDefault(pool, 1);

        if (nextGroup is null || nextGroup.Count == 0) throw new UnreachableException();
        if (nextGroup[0].Player.Score < group[0].Player.Score - 1) return false; // If score difference is more than one skip

        Debug.WriteLine("\nOptimizing odd group before regular pairing");

        var grouppedByPairingBalancer = group
            .GroupBy(w => w.PairingBalancer)
            .OrderByDescending(g => g.Key);

        PrintGroupsOfPlayers(grouppedByPairingBalancer);

        foreach (var groupPb in grouppedByPairingBalancer)
        {
            List<PlayerWrapper> candidates = [.. groupPb.OrderBy(w => w.Player.Place)];

            while (candidates.Count > 0)
            {
                PlayerWrapper wrapper = _pairingMethod switch
                {
                    PairingMethod.Strongest => candidates.First(),
                    PairingMethod.Weakest => candidates.Last(),
                    _ => candidates.ElementAt(Utils.Random.Next(candidates.Count))
                };

                candidates.Remove(wrapper);

                List<PlayerWrapper> tmp = [.. group
                    .Where(w => !w.Equals(wrapper))
                    .Select(w => new PlayerWrapper(w.Player)
                    {
                        PairingBalancer = w.PairingBalancer,
                        TemporaryForbiddenPairing = [.. w.TemporaryForbiddenPairing]
                    })];

                if (MakePairing(tmp).Status != PairingGenerationStatus.Success) continue;

                List<PlayerWrapper> opponents = [.. pool
                    .Where(w => !w.Equals(wrapper))
                    .Where(w => w.Player.Score < wrapper.Player.Score)
                    .Where(w => !wrapper.TemporaryForbiddenPairing.Contains(w.Player))
                    .Where(w => !wrapper.ForbiddenPairing.Contains(w.Player))];

                if (TryPairCloseMatch(pairings, wrapper, opponents)) return true;
            }
        }

        FailedOddGroups.Add(key);
        return false;
    }

    private static bool TryPairExactMatch(
        List<Match> pairings,
        PlayerWrapper wrapper,
        List<PlayerWrapper> opponents)
    {
        List<PlayerWrapper> pool = [.. opponents.Where(w => w.Player.Score == wrapper.Player.Score)];

        if (pool.Count == 0) return false;

        if (_avoidSameCityPairing && _round!.RoundIndex < 2)
            pool = TryAvoidSameClub(wrapper, pool);

        PlayerWrapper opponent = OpponentSelection(_pairingMethod, pool);

        return PairPlayers(pairings, wrapper, opponent);
    }

    private static bool TryPairCloseMatch(
        List<Match> pairings,
        PlayerWrapper wrapper,
        List<PlayerWrapper> opponents)
    {
        List<PlayerWrapper> pool = [.. opponents.Where(w =>
            w.Player.Score >= wrapper.Player.Score - 1 &&
            w.Player.Score <= wrapper.Player.Score + 1)];

        if (pool.Count == 0) return false;

        // Try to pair lowest pairing balancer first
        pool = TryGetMinMetric(pool, w => w.PairingBalancer);

        if (_avoidSameCityPairing && _round!.RoundIndex < 2)
            pool = TryAvoidSameClub(wrapper, pool);

        PlayerWrapper opponent = OpponentSelection(_additionMethod, pool);

        return PairPlayers(pairings, wrapper, opponent);
    }

    private static bool TryPairNextAvailable(
        List<Match> pairings,
        PlayerWrapper wrapper,
        List<PlayerWrapper> opponents)
    {
        List<PlayerWrapper>? pool = TryGetGroupOrDefault(opponents, 0);

        if (pool is null) return false;

        // Try to avoid high handicap pairings
        pool = TryGetMinMetric(pool, w => Utils.CalculateHandicap(
                wrapper.Player,
                w.Player,
                _handicapReduction,
                _handicapBasedMm,
                _handicapMaxNine));

        if (_avoidSameCityPairing && _round!.RoundIndex < 2)
            pool = TryAvoidSameClub(wrapper, pool);

        PlayerWrapper opponent = OpponentSelection(_additionMethod, pool);

        return PairPlayers(pairings, wrapper, opponent);
    }

    private static bool TryPairRematch(
        List<Match> pairings,
        PlayerWrapper wrapper,
        List<PlayerWrapper> notPaired)
    {
        List<PlayerWrapper> pool = [.. notPaired
            .Where(w => !w.Equals(wrapper))
            .Where(w => !wrapper.TemporaryForbiddenPairing.Contains(w.Player))];

        if (pool.Count == 0) return false;

        pool = TryGetMinMetric(pool, w => wrapper.Player.Opponents.Values.Count(p => p.Equals(w.Player)));
        pool = TryGetMinMetric(pool, w => (int)(Math.Abs(wrapper.Player.Score - w.Player.Score) * 2));
        pool = TryGetMinMetric(pool, w => Utils.CalculateHandicap(
            wrapper.Player,
            w.Player,
            _handicapReduction,
            _handicapBasedMm,
            _handicapMaxNine));

        PlayerWrapper opponent = OpponentSelection(_additionMethod, pool);

        Debug.WriteLine("\nRematch used: ");
        return PairPlayers(pairings, wrapper, opponent);
    }

    private static bool TryRemoveLastPairing(
        List<Match> pairings,
        PlayerWrapper wrapper)
    {
        if (pairings.Count == 0) return false;

        // Not possible to make pairing, remove last made
        Match m = pairings[^1];
        UnpairPlayers(pairings, m.P1, m.P2);
        wrapper.TemporaryForbiddenPairing.Clear();
        m.P1.TemporaryForbiddenPairing.Add(m.P2.Player);
        m.P2.TemporaryForbiddenPairing.Add(m.P1.Player);

        return true;
    }

    private static List<PlayerWrapper> TryAvoidSameClub(PlayerWrapper wrapper, List<PlayerWrapper> pool)
    {
        string club = wrapper.Player.Data.Club;
        List<PlayerWrapper> filtered = [.. pool.Where(w => w.Player.Data.Club != club)];
        return filtered.Count == 0 ? pool : filtered;
    }

    private static PlayerWrapper OpponentSelection(
        PairingMethod method,
        List<PlayerWrapper> pool) => method switch
        {
            PairingMethod.Strongest => pool[0],
            PairingMethod.Weakest => pool[^1],
            _ => pool[Utils.Random.Next(pool.Count)],
        };

    private static bool PairPlayers(
        List<Match> pairings,
        PlayerWrapper w1,
        PlayerWrapper w2)
    {
        pairings.Add(new(w1, w2));
        w1.IsPaired = true;
        w2.IsPaired = true;

        Debug.WriteLine("\nPlayers paired: ");
        PrintPlayer(w1.Player);
        PrintPlayer(w2.Player);

        return true;
    }

    private static void UnpairPlayers(
        List<Match> pairings,
        PlayerWrapper w1,
        PlayerWrapper w2)
    {
        pairings.Remove(new(w1, w2));
        w1.IsPaired = false;
        w2.IsPaired = false;

        Debug.WriteLine("\nPlayers unpaired: ");
        PrintPlayer(w1.Player);
        PrintPlayer(w2.Player);
    }

    private static List<PlayerWrapper> TryGetMinMetric(
        List<PlayerWrapper> pool,
        Func<PlayerWrapper, int> metricCalculator)
    {
        List<PlayerWrapper> filtered = [];
        int min = int.MaxValue;

        foreach (var w in pool)
        {
            int tmpMin = metricCalculator(w);

            if (tmpMin < min)
            {
                min = tmpMin;
                filtered.Clear();
                filtered.Add(w);
            }
            else if (tmpMin == min)
            {
                filtered.Add(w);
            }
        }

        return filtered.Count == 0 ? pool : filtered;
    }

    private static List<PlayerWrapper>? TryGetGroupOrDefault(List<PlayerWrapper> pool, int offset)
        => pool.GroupBy(w => w.Player.Score).Skip(offset).FirstOrDefault()?.ToList();
}
