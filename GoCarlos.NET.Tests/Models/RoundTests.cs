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

namespace GoCarlos.NET.Tests.Models;

public class RoundTests
{
    readonly Player player, opponent;

    public RoundTests()
    {
        player = new()
        {
            Data = new()
            {
                Name = "Test",
                Last_Name = "Player",
                Grade = "1d"
            }
        };

        opponent = new()
        {
            Data = new()
            {
                Name = "Opponent",
                Last_Name = "Player",
                Grade = "1d"
            }
        };
    }

    [Fact]
    public void AddPlayer_AddsPlayerToPlayersAndUnpairedPlayers()
    {
        Round round = new(1);
        round.AddPlayer(player);

        Assert.Contains(round.RoundIndex, player.RoundsPlaying);
        Assert.Contains(player, round.Players);
        Assert.Contains(player, round.UnpairedPlayers);
    }

    [Fact]
    public void AddPlayer_PlayerAlreadyPairedInRound_DoesNotChangePairingState()
    {
        var round = new Round(1);
        round.AddPlayer(player);
        round.AddPlayer(opponent);
        round.AddPairing(player, opponent, 9, true, false);
        var originalPairing = player.Pairings[round.RoundIndex];
        var originalPairingCount = round.Pairings.Count;
        player.RoundsPlaying.Remove(round.RoundIndex);

        round.AddPlayer(player);

        Assert.Contains(round.RoundIndex, player.RoundsPlaying);
        Assert.Contains(player, round.Players);
        Assert.DoesNotContain(player, round.UnpairedPlayers);
        Assert.Single(round.Pairings);
        Assert.Same(originalPairing, player.Pairings[round.RoundIndex]);
        Assert.Equal(originalPairingCount, round.Pairings.Count);
    }

    [Fact]
    public void AddPlayer_PlayerAlreadyInRound_DoesNotChangeRoundMembership()
    {
        var round = new Round(1);
        round.AddPlayer(player);
        round.UnpairedPlayers.Remove(player);
        var existingRounds = player.RoundsPlaying.ToHashSet();
        var existingPlayers = round.Players.ToHashSet();

        round.AddPlayer(player);

        Assert.Equal(existingRounds, player.RoundsPlaying);
        Assert.Equal(existingPlayers, round.Players);
        Assert.DoesNotContain(player, round.UnpairedPlayers);
    }

    [Fact]
    public void AddPlayer_PlayerNotPairedInRound_AddsToUnpairedPlayers()
    {
        var round = new Round(2);

        round.AddPlayer(player);

        Assert.Contains<sbyte>(2, player.RoundsPlaying);
        Assert.Contains(player, round.Players);
        Assert.Contains(player, round.UnpairedPlayers);
    }

    [Fact]
    public void RemovePlayer_PlayerNotPaired_RemovesPlayerFromPlayersAndUnpairedPlayers()
    {
        Round round = new(1)
        {
            Players = [player],
            UnpairedPlayers = [player]
        };
        round.RemovePlayer(player);

        Assert.DoesNotContain(round.RoundIndex, player.RoundsPlaying);
        Assert.DoesNotContain(player, round.Players);
        Assert.DoesNotContain(player, round.UnpairedPlayers);
    }

    [Fact]
    public void RemovePlayer_PlayerPaired_RemovePairingAndPlayerFromPlayersAndUnpairedPlayers()
    {
        Round round = new(1)
        {
            Players = [player, opponent],
            UnpairedPlayers = [player, opponent]
        };

        round.AddPairing(player, opponent, 9, true, false);

        Assert.Single(round.Pairings);

        round.RemovePlayer(player);

        Assert.Empty(round.Pairings);
        Assert.Empty(player.Pairings);
        Assert.Empty(opponent.Pairings);
        Assert.DoesNotContain(round.RoundIndex, player.RoundsPlaying);
        Assert.DoesNotContain(player, round.Players);
        Assert.DoesNotContain(player, round.UnpairedPlayers);
        Assert.False(player.Opponents.ContainsKey(1));
        Assert.False(opponent.Opponents.ContainsKey(1));

    }

    [Fact]
    public void RemovePlayer_ByePairing_RefreshesBoardNumbers()
    {
        var bye = new Player { Group = Group.Bye };
        var third = new Player();
        var round = new Round(1)
        {
            Players = [player, opponent, third, bye],
            UnpairedPlayers = [player, opponent, third, bye]
        };

        Pairing? byePairing = round.AddPairing(player, bye, 0, true, false);
        Pairing? normalPairing = round.AddPairing(opponent, third, 9, true, false);
        Assert.NotNull(byePairing);
        Assert.NotNull(normalPairing);
        normalPairing.BoardNumber = 2;
        byePairing.BoardNumber = 1;

        round.RemovePlayer(player);

        Assert.DoesNotContain(byePairing, round.Pairings);
        Assert.Contains(normalPairing, round.Pairings);
        Assert.Equal(1, normalPairing.BoardNumber);
        Assert.Empty(player.Pairings);
        Assert.DoesNotContain(player, round.Players);
        Assert.DoesNotContain(player, round.UnpairedPlayers);
    }

    [Fact]
    public void RemovePlayer_NormalPairing_RemovesPairingAndRefreshesLaterBoards()
    {
        var third = new Player();
        var fourth = new Player();
        var round = new Round(1)
        {
            Players = [player, opponent, third, fourth],
            UnpairedPlayers = [player, opponent, third, fourth]
        };

        Pairing? removedPairing = round.AddPairing(player, opponent, 9, true, false);
        Pairing? laterPairing = round.AddPairing(third, fourth, 9, true, false);
        Assert.NotNull(removedPairing);
        Assert.NotNull(laterPairing);
        removedPairing.BoardNumber = 1;
        laterPairing.BoardNumber = 2;

        round.RemovePlayer(player);

        Assert.DoesNotContain(removedPairing, round.Pairings);
        Assert.Contains(laterPairing, round.Pairings);
        Assert.Equal(1, laterPairing.BoardNumber);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AddPairing_PlayerNotInRound_ReturnsNullWithoutChangingState(bool firstPlayerIsMissing)
    {
        var first = new Player();
        var second = new Player();
        var round = new Round(1)
        {
            Players = [firstPlayerIsMissing ? second : first],
            UnpairedPlayers = [firstPlayerIsMissing ? second : first]
        };

        Pairing? pairing = round.AddPairing(first, second, 0, true, false);

        Assert.Null(pairing);
        Assert.Empty(round.Pairings);
        Assert.Empty(first.Pairings);
        Assert.Empty(second.Pairings);
        Assert.Empty(first.Opponents);
        Assert.Empty(second.Opponents);
        Assert.Empty(first.ColorBalancer);
        Assert.Empty(second.ColorBalancer);
        Assert.Empty(first.PairingBalancer);
        Assert.Empty(second.PairingBalancer);
        Assert.Single(round.Players);
        Assert.Single(round.UnpairedPlayers);
    }

    [Fact]
    public void AddPairing_AddsByePairing()
    {
        Player bye = new() { Group = Group.Bye };

        Round round = new(1)
        {
            Players = [player],
            UnpairedPlayers = [player]
        };

        Pairing? pairing = round.AddPairing(player, bye, 0, true, false);

        Assert.NotNull(pairing);
        Assert.Contains(pairing, round.Pairings);
        Assert.Equal(Result.BLACK_WON, pairing.Result);

        Assert.DoesNotContain(player, round.UnpairedPlayers);
        Assert.DoesNotContain(bye, round.UnpairedPlayers);
        Assert.DoesNotContain(bye, round.Players);

        Assert.Equal(bye, player.Opponents[round.RoundIndex]);
        Assert.Equal(player, bye.Opponents[round.RoundIndex]);

        Assert.Equal(-1, player.ColorBalancer[1]);
        Assert.Equal(1, player.ByeBalancer);
    }

    [Fact]
    public void AddPairing_ByeStillRequiresFirstPlayerInRound()
    {
        var absentPlayer = new Player();
        var bye = new Player { Group = Group.Bye };
        var round = new Round(1);

        Pairing? pairing = round.AddPairing(absentPlayer, bye, 0, true, false);

        Assert.Null(pairing);
        Assert.Empty(round.Pairings);
        Assert.Empty(absentPlayer.Pairings);
        Assert.Empty(absentPlayer.Opponents);
        Assert.Empty(bye.Pairings);
        Assert.Empty(bye.Opponents);
    }

    [Fact]
    public void AddPairing_ReturnNull_AlreadyByePairedInRound()
    {
        Player opponent = new();
        Player bye = new() { Group = Group.Bye };
        bye.Opponents[1] = opponent;

        Round round = new(1)
        {
            Players = [player, bye, opponent],
            UnpairedPlayers = [player]
        };

        Pairing? pairing = round.AddPairing(player, bye, 0, true, false);

        Assert.Null(pairing);
    }


    [Fact]
    public void AddPairing_SamePlayer_ReturnsNullWithoutChangingState()
    {
        Round round = new(1)
        {
            Players = [player],
            UnpairedPlayers = [player]
        };

        Pairing? pairing = round.AddPairing(player, player, 9, true, false);

        Assert.Null(pairing);
        Assert.Empty(round.Pairings);
        Assert.Contains(player, round.UnpairedPlayers);
        Assert.Empty(player.Pairings);
        Assert.Empty(player.Opponents);
        Assert.Empty(player.ColorBalancer);
        Assert.Empty(player.PairingBalancer);
    }

    [Fact]
    public void AddPairing_PlayerAlreadyPairedInRound_ReturnsNullAndDoesNotDuplicatePairing()
    {
        Round round = new(1)
        {
            Players = [player, opponent],
            UnpairedPlayers = [player, opponent]
        };

        Pairing? firstPairing = round.AddPairing(player, opponent, 9, true, false);
        Pairing? duplicatePairing = round.AddPairing(opponent, player, 9, true, false);

        Assert.NotNull(firstPairing);
        Assert.Null(duplicatePairing);
        Assert.Single(round.Pairings);
        Assert.Empty(round.UnpairedPlayers);
    }

    [Theory]
    [InlineData(true, 30, 20, "1d", "5k", 8, false)]
    [InlineData(true, 20, 30, "1d", "5k", 8, true)]
    [InlineData(false, 0, 0, "1d", "5k", 3, false)]
    [InlineData(false, 0, 0, "5k", "1d", 3, true)]
    public void AddPairing_AddsPairingAndUpdatesPlayers(
        bool handicapBasedMm,
        decimal playerScore,
        decimal opponentScore,
        string playerGrade,
        string opponentGrade,
        int expectedHandicap,
        bool expectPlayerBlack
    )
    {
        player.Score = playerScore;
        player.Grade = playerGrade;
        opponent.Score = opponentScore;
        opponent.Grade = opponentGrade;

        Round round = new(1)
        {
            Players = [player, opponent],
            UnpairedPlayers = [player, opponent]
        };

        Pairing? pairing = round.AddPairing(
            player, opponent, 2, handicapBasedMm, false);

        Assert.NotNull(pairing);
        Assert.Equal(expectedHandicap, pairing.Handicap);
        Assert.Same(expectPlayerBlack ? player : opponent, pairing.Black);
        Assert.Same(expectPlayerBlack ? opponent : player, pairing.White);

        Assert.Contains(pairing, round.Pairings);
        Assert.DoesNotContain(player, round.UnpairedPlayers);
        Assert.DoesNotContain(opponent, round.UnpairedPlayers);
        Assert.Same(opponent, player.Opponents[round.RoundIndex]);
        Assert.Same(player, opponent.Opponents[round.RoundIndex]);
    }

    [Fact]
    public void AddPairing_HandicapZero_PairsHigherColorBalanceAsBlack()
    {
        player.ColorBalancer[0] = 2;
        opponent.ColorBalancer[0] = -2;
        player.Score = opponent.Score;

        var round = new Round(1) { Players = [player, opponent], UnpairedPlayers = [player, opponent] };
        Pairing? pairing = round.AddPairing(player, opponent, 9, true, false);

        Assert.NotNull(pairing);
        Assert.Equal(0, pairing.Handicap);
        Assert.Same(player, pairing.Black);
        Assert.Same(opponent, pairing.White);
    }

    [Theory]
    [InlineData(30, 20, -1, 1)]
    [InlineData(20, 30, 1, -1)]
    [InlineData(20, 20, 0, 0)]
    public void AddPairing_HandicapZero_UpdatesPairingBalancerByScore(
        decimal playerScore,
        decimal opponentScore,
        int expectedPlayerBalancer,
        int expectedOpponentBalancer)
    {
        player.Score = playerScore;
        opponent.Score = opponentScore;

        var round = new Round(1) { Players = [player, opponent], UnpairedPlayers = [player, opponent] };
        Pairing? pairing = round.AddPairing(player, opponent, 9, true, false);

        Assert.NotNull(pairing);
        Assert.Equal(expectedPlayerBalancer, player.PairingBalancer.GetValueOrDefault(round.RoundIndex));
        Assert.Equal(expectedOpponentBalancer, opponent.PairingBalancer.GetValueOrDefault(round.RoundIndex));
    }

    [Fact]
    public void AddPairing_DifferentBalancerHistory_CanSwitchWhichPlayerIsBlack()
    {
        player.Score = opponent.Score;
        player.ColorBalancer[0] = 1;
        opponent.ColorBalancer[0] = -1;

        var round = new Round(1) { Players = [player, opponent], UnpairedPlayers = [player, opponent] };
        Pairing? pairing = round.AddPairing(player, opponent, 9, true, false);

        Assert.NotNull(pairing);
        Assert.Same(player, pairing.Black);
        Assert.Same(opponent, pairing.White);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AddPairing_ColorBalanceBranches_DeterministicallyCoverBothSides(bool playerHasHigherBalance)
    {
        player.ColorBalancer[0] = (sbyte)(playerHasHigherBalance ? 2 : -2);
        opponent.ColorBalancer[0] = (sbyte)(playerHasHigherBalance ? -2 : 2);
        player.Score = opponent.Score;
        var round = new Round(1) { Players = [player, opponent], UnpairedPlayers = [player, opponent] };

        Pairing? pairing = round.AddPairing(player, opponent, 9, true, false);

        Assert.NotNull(pairing);
        if (playerHasHigherBalance)
        {
            Assert.Same(player, pairing.Black);
            Assert.Same(opponent, pairing.White);
        }
        else
        {
            Assert.Same(opponent, pairing.Black);
            Assert.Same(player, pairing.White);
        }
    }

    [Fact]
    public void AddPairing_EqualColorBalances_UsesBothRandomColorBranches()
    {
        player.Score = opponent.Score;
        bool playerWasBlack = false;
        bool playerWasWhite = false;

        for (sbyte roundNumber = 1; roundNumber <= 40; roundNumber++)
        {
            var first = new Player { Score = 20m, Grade = "1d" };
            var second = new Player { Score = 20m, Grade = "1d" };
            var round = new Round(roundNumber) { Players = [first, second], UnpairedPlayers = [first, second] };

            Pairing? pairing = round.AddPairing(first, second, 9, true, false);

            Assert.NotNull(pairing);
            if (ReferenceEquals(pairing.Black, first)) playerWasBlack = true;
            if (ReferenceEquals(pairing.White, first)) playerWasWhite = true;
        }

        Assert.True(playerWasBlack);
        Assert.True(playerWasWhite);
    }

    [Fact]
    public void AddPairing_OpponentPairedInPreviousRound_UsesNewRoundDictionaries()
    {
        var firstOpponent = new Player { Score = 20m, Grade = "1d" };
        var roundOne = new Round(0) { Players = [player, firstOpponent], UnpairedPlayers = [player, firstOpponent] };
        roundOne.AddPairing(player, firstOpponent, 9, true, false);

        var roundTwo = new Round(1) { Players = [player, opponent], UnpairedPlayers = [player, opponent] };
        Pairing? pairing = roundTwo.AddPairing(player, opponent, 9, true, false);

        Assert.NotNull(pairing);
        Assert.Contains<sbyte>(0, player.Pairings.Keys);
        Assert.Contains<sbyte>(1, player.Pairings.Keys);
        Assert.True(player.Opponents.ContainsKey(0));
        Assert.True(player.Opponents.ContainsKey(1));
    }

    [Fact]
    public void RemovePairing_RemovesPairingAndUpdatesPlayers()
    {
        Round round = new(1)
        {
            Players = [player, opponent],
            UnpairedPlayers = [player, opponent]
        };

        Pairing? pairing = round.AddPairing(player, opponent, 9, true, false);
        Assert.NotNull(pairing);
        pairing!.BoardNumber = 7;

        var result = round.RemovePairing(pairing);

        Assert.Equal((true, 7), result);
        Assert.Empty(round.Pairings);
        Assert.Contains(pairing.Black, round.UnpairedPlayers);
        Assert.Contains(pairing.White, round.UnpairedPlayers);

        Assert.False(pairing.Black.Pairings.ContainsKey(round.RoundIndex));
        Assert.False(pairing.White.Pairings.ContainsKey(round.RoundIndex));
        Assert.False(pairing.Black.Opponents.ContainsKey(round.RoundIndex));
        Assert.False(pairing.White.Opponents.ContainsKey(round.RoundIndex));

        Assert.Equal(0, pairing.Black.PairingBalancer[round.RoundIndex]);
        Assert.Equal(0, pairing.White.PairingBalancer[round.RoundIndex]);
        Assert.Equal(0, pairing.Black.ColorBalancer[round.RoundIndex]);
        Assert.Equal(0, pairing.White.ColorBalancer[round.RoundIndex]);
    }

    [Fact]
    public void RemovePairing_ByePairing_DecreasesByeBalancerWithoutReaddingBye()
    {
        Player bye = new() { Group = Group.Bye };
        Round round = new(1)
        {
            Players = [player, bye],
            UnpairedPlayers = [player, bye]
        };

        Pairing? pairing = round.AddPairing(player, bye, 0, true, false);
        Assert.NotNull(pairing);

        var result = round.RemovePairing(pairing!);

        Assert.Equal((true, 0), result);
        Assert.Empty(round.Pairings);
        Assert.Contains(pairing.Black, round.UnpairedPlayers);
        Assert.DoesNotContain(pairing.White, round.UnpairedPlayers);

        Assert.False(pairing.Black.Pairings.ContainsKey(round.RoundIndex));
        Assert.False(pairing.White.Pairings.ContainsKey(round.RoundIndex));
        Assert.False(pairing.Black.Opponents.ContainsKey(round.RoundIndex));
        Assert.False(pairing.White.Opponents.ContainsKey(round.RoundIndex));

        Assert.Equal(0, pairing.Black.PairingBalancer[round.RoundIndex]);
        Assert.Equal(0, pairing.White.PairingBalancer[round.RoundIndex]);
        Assert.Equal(0, pairing.Black.ColorBalancer[round.RoundIndex]);
        Assert.Equal(0, pairing.White.ColorBalancer[round.RoundIndex]);
    }

    [Fact]
    public void RemovePairing_PairingNotInRound_ReturnsFalseWithoutChangingState()
    {
        Round round = new(1)
        {
            Players = [player, opponent],
            UnpairedPlayers = [player, opponent]
        };
        Pairing pairing = new() { BoardNumber = 7 };

        var result = round.RemovePairing(pairing);

        Assert.Equal((false, -1), result);
        Assert.Empty(round.Pairings);
        Assert.Contains(player, round.UnpairedPlayers);
        Assert.Contains(opponent, round.UnpairedPlayers);
    }

    [Fact]
    public void RemovePairing_MultiplePairings_RemovesOnlySelectedPairing()
    {
        var third = new Player();
        var fourth = new Player();
        var round = new Round(1)
        {
            Players = [player, opponent, third, fourth],
            UnpairedPlayers = [player, opponent, third, fourth]
        };

        Pairing? first = round.AddPairing(player, opponent, 9, true, false);
        Pairing? second = round.AddPairing(third, fourth, 9, true, false);
        Assert.NotNull(first);
        Assert.NotNull(second);
        first.BoardNumber = 1;
        second.BoardNumber = 2;

        var result = round.RemovePairing(first);

        Assert.Equal((true, 1), result);
        Assert.Single(round.Pairings);
        Assert.Contains(second, round.Pairings);
        Assert.Equal(2, second.BoardNumber);

        round.ResetBoardNumbers();

        Assert.Equal(1, second.BoardNumber);
    }

    [Fact]
    public void ResetBoardNumbers_ByePairingsAreLastAndExistingNumbersAreReplaced()
    {
        var regular = new Pairing(
            new Player { Place = 1, Rating = 1800 },
            new Player { Place = 2, Rating = 1700 }, 0, "", 0)
        { BoardNumber = 20 };
        var bye = new Player { Group = Group.Bye, Place = 1 };
        var byePairing = new Pairing(new Player { Place = 3 }, bye, 0, "BYE", 0) { BoardNumber = 1 };
        var round = new Round(0) { Pairings = [byePairing, regular] };

        round.ResetBoardNumbers();

        Assert.Equal(1, regular.BoardNumber);
        Assert.Equal(2, byePairing.BoardNumber);
    }

    [Fact]
    public void ResetBoardNumbers_RatingBreaksTiesInPlaceOrder()
    {
        var higherRating = new Pairing(
            new Player { Place = 1, Rating = 1900 },
            new Player { Place = 2, Rating = 1600 }, 0, "", 0);
        var lowerRating = new Pairing(
            new Player { Place = 1, Rating = 1800 },
            new Player { Place = 2, Rating = 1500 }, 0, "", 0);
        var round = new Round(0) { Pairings = [lowerRating, higherRating] };

        round.ResetBoardNumbers();

        Assert.Equal(1, higherRating.BoardNumber);
        Assert.Equal(2, lowerRating.BoardNumber);
    }

    [Fact]
    public void ResetBoardNumbers_EmptyRoundDoesNotAssignAnyBoards()
    {
        var round = new Round(0);

        round.ResetBoardNumbers();

        Assert.Empty(round.Pairings);
    }

    [Fact]
    public void ResetBoardNumbers_SortsByPlace()
    {
        var firstByPlace = new Pairing(
            new Player { Place = 1 },
            new Player { Place = 8 },
            0, "", 0);

        var secondByRating = new Pairing(
            new Player { Place = 7 },
            new Player { Place = 2 },
            0, "", 0);

        var thirdByRating = new Pairing(
            new Player { Place = 3 },
            new Player { Place = 6 },
            0, "", 0);

        var fourthByPlace = new Pairing(
            new Player { Place = 4 },
            new Player { Place = 5 },
            0, "", 0);

        var expectedOrder = new[]
        {
            firstByPlace,
            secondByRating,
            thirdByRating,
            fourthByPlace
        };
        var round = new Round(0);

        foreach (Pairing pairing in expectedOrder)
        {
            pairing.BoardNumber = 99;
            round.Pairings.Add(pairing);
        }

        round.ResetBoardNumbers();

        Assert.Equal(expectedOrder, round.Pairings.OrderBy(p => p.BoardNumber));
        Assert.Equal([1, 2, 3, 4], expectedOrder.Select(p => p.BoardNumber));
    }

    [Fact]
    public void RoundEquality_UsesRoundNumberAndSupportsNull()
    {
        var first = new Round(3);
        var same = new Round(3);
        var different = new Round(4);

        Assert.True(first.Equals((object)same));
        Assert.True(first.Equals(same));
        Assert.False(first.Equals((object)different));
        Assert.False(first.Equals((object?)null));
        Assert.False(first.Equals((Round?)null));
        Assert.Equal(first.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(first.GetHashCode(), different.GetHashCode());
    }

    [Fact]
    public void RoundEqualityOperators_UseRoundNumber()
    {
        var first = new Round(3);
        var same = new Round(3);
        var different = new Round(4);

        Assert.NotNull(first);
        Assert.True(first == same);
        Assert.False(first != same);
        Assert.True(first != different);
    }

    [Fact]
    public void RoundToString_IncludesRoundNumber()
    {
        var round = new Round(7);

        Assert.Equal("Round 7", round.ToString());
    }
}
