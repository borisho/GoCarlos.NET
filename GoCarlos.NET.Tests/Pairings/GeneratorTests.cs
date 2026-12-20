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
using GoCarlos.NET.Pairings;
using GoCarlos.NET.Pairings.Records;
using System.Diagnostics;

namespace GoCarlos.NET.Tests.Pairings;

public class GeneratorTests
{
    [Fact]
    public void Pair_EmptyPlayerList_ReturnsNoValidPairing()
    {
        PairParameters parameters = CreateParameters(new Round(0));

        PairingGenerationResult result = Generator.Pair(parameters, []);

        Assert.Equal(PairingGenerationStatus.NoValidPairing, result.Status);
        Assert.Empty(result.Pairings);
    }

    [Fact]
    public void Pair_PairablePlayers_ReturnsSuccessfulPairing()
    {
        Round round = new(0);
        Player black = new();
        Player white = new();
        round.AddPlayer(black);
        round.AddPlayer(white);

        PairingGenerationResult result = Generator.Pair(CreateParameters(round), [black, white]);

        Assert.Equal(PairingGenerationStatus.Success, result.Status);
        var (P1, P2) = Assert.Single(result.Pairings);
        Assert.Contains(P1.Player, new[] { black, white });
        Assert.Contains(P2.Player, new[] { black, white });
        Assert.NotEqual(P1.Player, P2.Player);
    }

    [Fact]
    public void Pair_UnexpectedAlgorithmFailure_PropagatesException()
    {
        Round round = new(0);
        Player[] players = [new(), new(), new()];
        foreach (Player player in players)
        {
            round.AddPlayer(player);
        }

        Assert.Throws<UnreachableException>(() => Generator.Pair(CreateParameters(round), [.. players]));
    }

    // 1. Selection inside a score group

    [Fact]
    public void Pair_SameScore_StrongestPairsNeighbours()
    {
        Player a = P("A", 5), b = P("B", 5), c = P("C", 5), d = P("D", 5);

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(1), PairingMethod.Strongest, PairingMethod.Strongest), [a, b, c, d]);

        AssertValid(result, [a, b, c, d]);
        AssertPairs(result, (a, b), (c, d));
    }

    [Fact]
    public void Pair_SameScore_WeakestPairsTopWithBottom()
    {
        Player a = P("A", 5), b = P("B", 5), c = P("C", 5), d = P("D", 5);

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(1), PairingMethod.Weakest, PairingMethod.Weakest), [a, b, c, d]);

        AssertValid(result, [a, b, c, d]);
        AssertPairs(result, (a, d), (b, c));
    }

    // 2. Score groups

    [Fact]
    public void Pair_TwoEvenScoreGroups_PairsInsideGroups()
    {
        Player a = P("A", 10), b = P("B", 10), c = P("C", 9), d = P("D", 9);

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(1), PairingMethod.Weakest, PairingMethod.Weakest), [a, b, c, d]);

        AssertValid(result, [a, b, c, d]);
        AssertPairs(result, (a, b), (c, d));
    }

    [Fact]
    public void Pair_CloseMatch_PrefersLowerPairingBalancer()
    {
        Player a = P("A", 10), b = P("B", 9), c = P("C", 9), d = P("D", 8);
        b.PairingBalancer[0] = 1; // B already played up in a previous round

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(1), PairingMethod.Strongest, PairingMethod.Strongest), [a, b, c, d]);

        AssertValid(result, [a, b, c, d]);
        AssertPairs(result, (a, c), (b, d));
    }

    // 3. History, backtracking and failure

    [Fact]
    public void Pair_PreviousOpponents_AreAvoided()
    {
        Player a = P("A", 5), b = P("B", 5), c = P("C", 5), d = P("D", 5);
        PlayedBefore(a, b);

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(1), PairingMethod.Strongest, PairingMethod.Strongest), [a, b, c, d]);

        AssertValid(result, [a, b, c, d]);
        AssertPairs(result, (a, c), (b, d));
    }

    [Fact]
    public void Pair_DeadEnd_BacktracksAndFindsValidPairing()
    {
        Player a = P("A", 5), b = P("B", 5), c = P("C", 5), d = P("D", 5);
        PlayedBefore(c, d); // A-B first would leave C-D, which is forbidden

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(1), PairingMethod.Strongest, PairingMethod.Strongest), [a, b, c, d]);

        AssertValid(result, [a, b, c, d]);
        AssertPairs(result, (a, c), (b, d));
    }

    [Fact]
    public void Pair_EveryoneAlreadyPlayedEachOther_ReturnsNoValidPairing()
    {
        Player a = P("A", 5), b = P("B", 5), c = P("C", 5), d = P("D", 5);
        PlayedBefore(a, b); PlayedBefore(a, c); PlayedBefore(a, d);
        PlayedBefore(b, c); PlayedBefore(b, d); PlayedBefore(c, d);

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(3), PairingMethod.Strongest, PairingMethod.Strongest), [a, b, c, d]);

        Assert.Equal(PairingGenerationStatus.NoValidPairing, result.Status);
        Assert.Empty(result.Pairings);
    }

    // 4. Two-player collision

    [Theory]
    [InlineData(true, PairingGenerationStatus.Success)]
    [InlineData(false, PairingGenerationStatus.Cancelled)]
    public void Pair_TwoPlayersWhoAlreadyPlayed_AsksForConfirmation(bool confirm, PairingGenerationStatus expected)
    {
        Player a = P("A", 5), b = P("B", 5);
        PlayedBefore(a, b);
        int asked = 0;

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(1), PairingMethod.Strongest, PairingMethod.Strongest), [a, b],
            confirmCollision: (_, _) => { asked++; return confirm; });

        Assert.Equal(1, asked);
        Assert.Equal(expected, result.Status);
        if (confirm) AssertPairs(result, (a, b));
        else Assert.Empty(result.Pairings);
    }

    [Fact]
    public void Pair_TwoPlayersWhoAlreadyPlayed_WithoutCallback_ReturnsNoValidPairing()
    {
        Player a = P("A", 5), b = P("B", 5);
        PlayedBefore(a, b);

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(1), PairingMethod.Strongest, PairingMethod.Strongest), [a, b]);

        Assert.Equal(PairingGenerationStatus.NoValidPairing, result.Status);
    }

    // 4b. Rematch fallback

    [Fact]
    public void Pair_ValidPairingExists_DoesNotAskForRematches()
    {
        Player a = P("A", 5), b = P("B", 5), c = P("C", 5), d = P("D", 5);
        PlayedBefore(a, b);
        int asked = 0;

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(1), PairingMethod.Strongest, PairingMethod.Strongest), [a, b, c, d],
            confirmCollision: (_, _) => { asked++; return true; });

        Assert.Equal(0, asked);
        AssertValid(result, [a, b, c, d]);
        Assert.Empty(result.Rematches);
    }

    [Fact]
    public void Pair_EveryoneAlreadyPlayed_UserConfirms_PairsWithRematches()
    {
        Player a = P("A", 5), b = P("B", 5), c = P("C", 5), d = P("D", 5);
        PlayedBefore(a, b); PlayedBefore(a, c); PlayedBefore(a, d);
        PlayedBefore(b, c); PlayedBefore(b, d); PlayedBefore(c, d);
        int asked = 0;

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(3), PairingMethod.Strongest, PairingMethod.Strongest), [a, b, c, d],
            confirmCollision: (_, _) => { asked++; return true; });

        Assert.Equal(1, asked);
        AssertValid(result, [a, b, c, d], allowRematches: true);
        Assert.Equal(2, result.Rematches.Count);
    }

    [Fact]
    public void Pair_EveryoneAlreadyPlayed_UserDeclines_IsCancelled()
    {
        Player a = P("A", 5), b = P("B", 5), c = P("C", 5), d = P("D", 5);
        PlayedBefore(a, b); PlayedBefore(a, c); PlayedBefore(a, d);
        PlayedBefore(b, c); PlayedBefore(b, d); PlayedBefore(c, d);

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(3), PairingMethod.Strongest, PairingMethod.Strongest), [a, b, c, d],
            confirmCollision: (_, _) => false);

        Assert.Equal(PairingGenerationStatus.Cancelled, result.Status);
        Assert.Empty(result.Pairings);
    }

    [Fact]
    public void Pair_OnePlayerPlayedEveryone_UsesOnlyOneRematch()
    {
        Player a = P("A", 5), b = P("B", 5), c = P("C", 5), d = P("D", 5);
        PlayedBefore(a, b); PlayedBefore(a, c); PlayedBefore(a, d);

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(3), PairingMethod.Strongest, PairingMethod.Strongest), [a, b, c, d],
            confirmCollision: (_, _) => true);

        AssertValid(result, [a, b, c, d], allowRematches: true);
        var rematch = Assert.Single(result.Rematches);
        Assert.Contains(a, new[] { rematch.P1.Player, rematch.P2.Player });
    }

    [Fact]
    public void Pair_Rematch_PrefersOpponentMetFewestTimes()
    {
        Player a = P("A", 5), b = P("B", 5), c = P("C", 5), d = P("D", 5);
        PlayedBefore(a, b); PlayedBefore(a, b); // A met B twice
        PlayedBefore(a, c); PlayedBefore(a, d);

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(4), PairingMethod.Strongest, PairingMethod.Strongest), [a, b, c, d],
            confirmCollision: (_, _) => true);

        AssertValid(result, [a, b, c, d], allowRematches: true);
        AssertPairs(result, (a, c), (b, d));
    }

    [Fact]
    public void Pair_Rematches_AreSnapshotOfOtherRoundsOnly()
    {
        Player a = P("A", 5), b = P("B", 5);
        a.Opponents[0] = b; b.Opponents[0] = a;
        a.Opponents[2] = b; b.Opponents[2] = a;

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(3), PairingMethod.Strongest, PairingMethod.Strongest), [a, b],
            confirmCollision: (_, _) => true);

        Rematch rematch = Assert.Single(result.Rematches);
        Assert.Equal([0, 2], rematch.PreviousRounds);

        // Simulate adding the pairing to the current round: the result must not change
        a.Opponents[3] = b; b.Opponents[3] = a;
        Assert.Equal([0, 2], Assert.Single(result.Rematches).PreviousRounds);
    }

    // 5. Same club avoidance

    [Fact]
    public void Pair_AvoidSameClub_InEarlyRound_PairsDifferentClubs()
    {
        Player a = P("A", 5, "X"), b = P("B", 5, "X"), c = P("C", 5, "Y"), d = P("D", 5, "Y");

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(0), PairingMethod.Strongest, PairingMethod.Strongest, avoidSameClub: true),
            [a, b, c, d]);

        AssertValid(result, [a, b, c, d]);
        AssertPairs(result, (a, c), (b, d));
    }

    [Fact]
    public void Pair_AvoidSameClub_FromThirdRound_IsIgnored()
    {
        Player a = P("A", 5, "X"), b = P("B", 5, "X"), c = P("C", 5, "Y"), d = P("D", 5, "Y");

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(2), PairingMethod.Strongest, PairingMethod.Strongest, avoidSameClub: true),
            [a, b, c, d]);

        AssertValid(result, [a, b, c, d]);
        AssertPairs(result, (a, b), (c, d));
    }

    // 6. Odd top score group

    [Theory]
    [InlineData(PairingMethod.Strongest, "A")]
    [InlineData(PairingMethod.Weakest, "C")]
    public void Pair_OddTopGroup_MovesOnePlayerDown(PairingMethod method, string expectedDown)
    {
        Player a = P("A", 2), b = P("B", 2), c = P("C", 2), d = P("D", 1);
        Player[] top = [a, b, c];

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(1), method, PairingMethod.Strongest), [a, b, c, d]);

        AssertValid(result, [a, b, c, d]);
        Player down = top.Single(p => p.Data.Name == expectedDown);
        Player[] rest = [.. top.Where(p => p != down)];
        AssertPairs(result, (down, d), (rest[0], rest[1]));
    }

    [Fact]
    public void Pair_OddTopGroupTrial_DoesNotAskUser()
    {
        Player a = P("A", 2), b = P("B", 2), c = P("C", 2), d = P("D", 1);
        PlayedBefore(b, c); // trial pairing B-C inside the top group must not open a dialog
        int asked = 0;

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(1), PairingMethod.Strongest, PairingMethod.Strongest), [a, b, c, d],
            confirmCollision: (_, _) => { asked++; return true; });

        Assert.Equal(0, asked);
        AssertValid(result, [a, b, c, d]);
        AssertPairs(result, (b, d), (a, c));
    }

    // 7. BYE handling

    [Fact]
    public void Pair_OddPlayersWithByePlayer_PairsOnePlayerWithBye()
    {
        Round round = new(0);
        Player[] players = [new(), new(), new()];
        foreach (Player player in players)
            round.AddPlayer(player);
        Player bye = new() { Group = Group.Bye };
        List<Player> input = [.. players];

        PairingGenerationResult result = Generator.Pair(CreateParameters(round), input, bye);

        Assert.Equal(PairingGenerationStatus.Success, result.Status);
        Assert.Equal(2, result.Pairings.Count);
        Assert.Single(result.Pairings, p => p.P2.Player == bye);
        Assert.Equal(3, input.Count);
    }

    [Fact]
    public void Pair_OddPlayersWithByeAlreadyAssigned_ReturnsByeAlreadyAssigned()
    {
        Round round = new(0);
        Player byeOwner = new();
        Player[] players = [new(), new(), new()];
        Player bye = new() { Group = Group.Bye };
        round.AddPlayer(byeOwner);
        foreach (Player player in players) round.AddPlayer(player);
        Assert.NotNull(round.AddPairing(byeOwner, bye, 0, true, false));

        PairingGenerationResult result = Generator.Pair(CreateParameters(round), [.. players], bye);

        Assert.Equal(PairingGenerationStatus.ByeAlreadyAssigned, result.Status);
        Assert.Empty(result.Pairings);
    }

    [Theory]
    [InlineData(PairingMethod.Strongest, "C")]
    [InlineData(PairingMethod.Weakest, "B")]
    public void Pair_OddPlayersWithBye_ByeGoesToRemainingPlayer(PairingMethod method, string expectedBye)
    {
        Player a = P("A", 5), b = P("B", 5), c = P("C", 5);
        Player bye = new() { Group = Group.Bye };
        List<Player> input = [a, b, c];

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(1), method, method), input, bye);

        AssertValid(result, [a, b, c, bye]);
        Player byeOwner = input.Single(p => p.Data.Name == expectedBye);
        Player[] rest = [.. input.Where(p => p != byeOwner)];
        AssertPairs(result, (byeOwner, bye), (rest[0], rest[1]));
        Assert.Equal(3, input.Count);
    }

    [Fact]
    public void Pair_EvenPlayersWithBye_DoesNotUseBye()
    {
        Player a = P("A", 5), b = P("B", 5), c = P("C", 5), d = P("D", 5);
        Player bye = new() { Group = Group.Bye };

        PairingGenerationResult result = Generator.Pair(
            Params(new Round(1), PairingMethod.Random, PairingMethod.Random), [a, b, c, d], bye);

        AssertValid(result, [a, b, c, d]);
        Assert.DoesNotContain(result.Pairings, p => p.P1.Player == bye || p.P2.Player == bye);
    }

    // 8. Random method invariants

    [Theory]
    [InlineData(PairingMethod.Random)]
    [InlineData(PairingMethod.Cross)]
    public void Pair_RandomSelection_AlwaysProducesValidPairing(PairingMethod method)
    {
        Player[] players =
        [
            P("A", 3), P("B", 3), P("C", 2), P("D", 2), P("E", 2),
            P("F", 2), P("G", 1), P("H", 1), P("I", 0)
        ];
        PlayedBefore(players[0], players[1]);
        PlayedBefore(players[2], players[3]);
        PlayedBefore(players[6], players[7]);
        Player bye = new() { Group = Group.Bye };

        for (int i = 0; i < 200; i++)
        {
            PairingGenerationResult result = Generator.Pair(
                Params(new Round(1), method, method), [.. players], bye);

            AssertValid(result, [.. players, bye]);
        }
    }

    // Helpers

    private static PairParameters CreateParameters(Round round) => new(
        round,
        AvoidSameCityPairing: false,
        HandicapReduction: 2,
        HandicapBasedMm: true,
        HandicapMaxNine: true,
        TopGroupPairingMethod: PairingMethod.Cross,
        PairingMethod: PairingMethod.Random,
        AdditionMethod: PairingMethod.Weakest);

    private static Player P(string name, decimal score, string club = "")
    {
        Player player = new() { Score = score };
        player.Data.Name = name;
        player.Data.Club = club;
        return player;
    }

    private static void PlayedBefore(Player p1, Player p2)
    {
        p1.Opponents[(sbyte)p1.Opponents.Count] = p2;
        p2.Opponents[(sbyte)p2.Opponents.Count] = p1;
    }

    private static PairParameters Params(
        Round round, PairingMethod pairing, PairingMethod addition, bool avoidSameClub = false) => new(
        round,
        AvoidSameCityPairing: avoidSameClub,
        HandicapReduction: 2,
        HandicapBasedMm: true,
        HandicapMaxNine: true,
        TopGroupPairingMethod: PairingMethod.Cross,
        PairingMethod: pairing,
        AdditionMethod: addition);

    /// <summary>
    /// Every expected player is paired exactly once, nobody plays themselves
    /// and no pair repeats a previous game.
    /// </summary>
    private static void AssertValid(PairingGenerationResult result, IReadOnlyCollection<Player> expectedPlayers,
        bool allowRematches = false)
    {
        Assert.Equal(PairingGenerationStatus.Success, result.Status);
        Assert.Equal(expectedPlayers.Count / 2, result.Pairings.Count);

        List<Player> paired = [.. result.Pairings.SelectMany(p => new[] { p.P1.Player, p.P2.Player })];
        Assert.Equal(paired.Count, paired.Distinct().Count());
        Assert.True(expectedPlayers.ToHashSet().SetEquals(paired));

        foreach ((PlayerWrapper p1, PlayerWrapper p2) in result.Pairings)
        {
            Assert.NotEqual(p1.Player, p2.Player);
            if (!allowRematches)
                Assert.DoesNotContain(p2.Player, p1.Player.Opponents.Values);
        }
    }

    private static void AssertPairs(PairingGenerationResult result, params (Player, Player)[] expected)
    {
        static string Key(Player x, Player y) => string.Join("|", new[] { x.Guid, y.Guid }.Order());

        HashSet<string> actual = [.. result.Pairings.Select(p => Key(p.P1.Player, p.P2.Player))];
        HashSet<string> wanted = [.. expected.Select(p => Key(p.Item1, p.Item2))];
        Assert.True(wanted.SetEquals(actual),
            "Expected: " + string.Join(", ", expected.Select(p => $"{p.Item1.Data.Name}-{p.Item2.Data.Name}"))
            + " Actual: " + string.Join(", ", result.Pairings.Select(p => $"{p.P1.Player.Data.Name}-{p.P2.Player.Data.Name}")));
    }
}

