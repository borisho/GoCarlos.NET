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

/// <summary>
/// Generates pairings independently for each call.
/// </summary>
/// <remarks>
/// Mutable generation state is held per call, so concurrent calls do not share pairing settings or search state.
/// Tournament and player collections must not be mutated while generation is running.
/// </remarks>
public static class Generator
{
    private sealed class GenerationContext(PairParameters parameters, bool allowRematches)
    {
        public Round Round { get; } = parameters.Round;
        public bool AvoidSameCityPairing { get; } = parameters.AvoidSameCityPairing;
        public bool HandicapBasedMm { get; } = parameters.HandicapBasedMm;
        public bool HandicapMaxNine { get; } = parameters.HandicapMaxNine;
        public int HandicapReduction { get; } = parameters.HandicapReduction;
        public PairingMethod TopGroupPairingMethod { get; } = parameters.TopGroupPairingMethod;
        public PairingMethod PairingMethod { get; } = parameters.PairingMethod;
        public PairingMethod AdditionMethod { get; } = parameters.AdditionMethod;
        public bool AllowRematches { get; } = allowRematches;
        public HashSet<string> FailedOddGroups { get; } = [];
    }

    /// <summary>
    /// Generates pairings for the supplied players using the specified pairing parameters.
    /// </summary>
    /// <param name="pp">The round and pairing options to use.</param>
    /// <param name="orderedPlayers">The players to pair, in pairing-priority order.</param>
    /// <param name="byePlayer">
    /// An optional bye player to add when <paramref name="orderedPlayers"/> has an odd count.
    /// The player is added only if not already present.
    /// </param>
    /// <param name="allowRematches">
    /// <see langword="true"/> to permit pairing players who have met before; otherwise, repeated opponents are avoided.
    /// </param>
    /// <returns>
    /// The generation status and any pairings. The status indicates success, that no valid
    /// pairing could be made, or that the bye player was already assigned in the round.
    /// </returns>
    /// <remarks>Each call creates an independent generation context and can run concurrently.</remarks>
    public static PairingGenerationResult Pair(
        PairParameters pp,
        List<Player> orderedPlayers,
        Player? byePlayer = null,
        bool allowRematches = false)
    {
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

        GenerationContext context = new(pp, allowRematches);

        Debug.WriteLine("\nCurrentRound: " + context.Round.RoundIndex);
        Debug.WriteLine("\nPairingMethod: " + context.PairingMethod);
        Debug.WriteLine("\nAdditionMethod: " + context.AdditionMethod);

        if (context.AllowRematches)
            Debug.WriteLine("\nPairing with rematches allowed");

        return RunPairing(context, orderedPlayers);
    }

    private static PairingGenerationResult RunPairing(GenerationContext context, List<Player> orderedPlayers)
    {
        List<PlayerWrapper> players = [.. orderedPlayers.Select(p => new PlayerWrapper(p) {
            PairingBalancer = p.CalculatePairingBalancer(context.Round.RoundIndex)
        })];
        Debug.WriteLine("\nOrdered players: ");
        PrintPlayers(players);

        context.FailedOddGroups.Clear();
        return MakePairing(context, players);
    }

    private static PairingGenerationResult MakePairing(GenerationContext context, List<PlayerWrapper> players)
    {
        List<Match> pairings = [];

        // Pairing algorithm
        while (true)
        {
            List<PlayerWrapper> notPaired = [.. players.Where(w => !w.IsPaired)];

            if (TryOptimizeOddGroup(context, pairings, notPaired)) continue;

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

            if (TryPairExactMatch(context, pairings, wrapper, opponents)) continue;
            if (TryPairCloseMatch(context, pairings, wrapper, opponents)) continue;
            if (TryPairNextAvailable(context, pairings, wrapper, opponents)) continue;
            if (context.AllowRematches && TryPairRematch(context, pairings, wrapper, notPaired)) continue;
            if (TryRemoveLastPairing(pairings, wrapper)) continue;

            return PairingGenerationResult.NoValidPairing();
        }

        return pairings.Count == 0
            ? PairingGenerationResult.NoValidPairing()
            : PairingGenerationResult.Succeeded(pairings, context.Round.RoundIndex);
    }

    private static bool TryOptimizeOddGroup(
        GenerationContext context,
        List<Match> pairings,
        List<PlayerWrapper> pool)
    {
        List<PlayerWrapper>? group = TryGetGroupOrDefault(pool, 0);

        if (group is null || group.Count == 1 || group.Count % 2 == 0) return false;

        string key = string.Join(",", group.Select(w => w.Player.Guid).Order());
        if (context.FailedOddGroups.Contains(key)) return false;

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
                PlayerWrapper wrapper = context.PairingMethod switch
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

                if (MakePairing(context, tmp).Status != PairingGenerationStatus.Success) continue;

                List<PlayerWrapper> opponents = [.. pool
                    .Where(w => !w.Equals(wrapper))
                    .Where(w => w.Player.Score < wrapper.Player.Score)
                    .Where(w => !wrapper.TemporaryForbiddenPairing.Contains(w.Player))
                    .Where(w => !wrapper.ForbiddenPairing.Contains(w.Player))];

                if (TryPairCloseMatch(context, pairings, wrapper, opponents)) return true;
            }
        }

        context.FailedOddGroups.Add(key);
        return false;
    }

    private static bool TryPairExactMatch(
        GenerationContext context,
        List<Match> pairings,
        PlayerWrapper wrapper,
        List<PlayerWrapper> opponents)
    {
        List<PlayerWrapper> pool = [.. opponents.Where(w => w.Player.Score == wrapper.Player.Score)];

        if (pool.Count == 0) return false;

        if (context.AvoidSameCityPairing && context.Round.RoundIndex < 2)
            pool = TryAvoidSameClub(wrapper, pool);

        PlayerWrapper opponent = OpponentSelection(context.PairingMethod, pool);

        return PairPlayers(pairings, wrapper, opponent);
    }

    private static bool TryPairCloseMatch(
        GenerationContext context,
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

        if (context.AvoidSameCityPairing && context.Round.RoundIndex < 2)
            pool = TryAvoidSameClub(wrapper, pool);

        PlayerWrapper opponent = OpponentSelection(context.AdditionMethod, pool);

        return PairPlayers(pairings, wrapper, opponent);
    }

    private static bool TryPairNextAvailable(
        GenerationContext context,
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
                context.HandicapReduction,
                context.HandicapBasedMm,
                context.HandicapMaxNine));

        if (context.AvoidSameCityPairing && context.Round.RoundIndex < 2)
            pool = TryAvoidSameClub(wrapper, pool);

        PlayerWrapper opponent = OpponentSelection(context.AdditionMethod, pool);

        return PairPlayers(pairings, wrapper, opponent);
    }

    private static bool TryPairRematch(
        GenerationContext context,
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
            context.HandicapReduction,
            context.HandicapBasedMm,
            context.HandicapMaxNine));

        PlayerWrapper opponent = OpponentSelection(context.AdditionMethod, pool);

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
