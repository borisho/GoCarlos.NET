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
using GoCarlos.NET.Models.Records;
using GoCarlos.NET.Pairings;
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

    private static PairParameters CreateParameters(Round round) => new(
        round,
        AvoidSameCityPairing: false,
        HandicapReduction: 2,
        HandicapBasedMm: true,
        HandicapMaxNine: true,
        TopGroupPairingMethod: PairingMethod.Cross,
        PairingMethod: PairingMethod.Random,
        AdditionMethod: PairingMethod.Weakest);
}
