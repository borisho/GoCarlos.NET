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
using GoCarlos.NET.Models.Comparers;
using GoCarlos.NET.Models.Enums;

namespace GoCarlos.NET.Tests.Models.Comparer;

public class MutualGameComparerTests
{
    private readonly MutualGameComparer comparer = new();

    [Fact]
    public void Compare_NullPlayers_ReturnsEqual()
    {
        Assert.Equal(0, comparer.Compare(null, null));
        Assert.Equal(0, comparer.Compare(new Player(), null));
        Assert.Equal(0, comparer.Compare(null, new Player()));
    }

    [Fact]
    public void Compare_SamePlayerReference_ReturnsEqual()
    {
        var player = new Player();

        Assert.Equal(0, comparer.Compare(player, player));
    }

    [Fact]
    public void Compare_NoMutualPairing_ReturnsEqual()
    {
        Assert.Equal(0, comparer.Compare(new Player(), new Player()));
    }

    [Theory]
    [InlineData(Result.BLACK_WON, true)]
    [InlineData(Result.WHITE_WON, false)]
    public void Compare_DecisiveResultOrdersWinnerAheadOfLoser(Result result, bool winnerIsBlack)
    {
        var (black, white) = CreateMutualGame(result, addPairingToWhite: true);
        Player winner = winnerIsBlack ? black : white;
        Player loser = winnerIsBlack ? white : black;

        Assert.True(comparer.Compare(winner, loser) > 0);
        Assert.True(comparer.Compare(loser, winner) < 0);
    }

    [Theory]
    [InlineData(Result.DRAW)]
    [InlineData(Result.BOTH_WON)]
    [InlineData(Result.BOTH_LOST)]
    [InlineData(Result.NONE)]
    public void Compare_DrawAndNonDecisiveResults_ReturnEqual(Result result)
    {
        var (black, white) = CreateMutualGame(result, addPairingToWhite: false);

        Assert.Equal(0, comparer.Compare(black, white));
        Assert.Equal(0, comparer.Compare(white, black));
    }

    [Theory]
    [InlineData(Result.BLACK_WON, -1)]
    [InlineData(Result.WHITE_WON, 1)]
    public void Compare_FindsPairingFromWhitePlayersHistory(Result result, int expectedWhiteVsBlackSign)
    {
        var (black, white) = CreateMutualGame(result, addPairingToWhite: true);

        Assert.Equal(expectedWhiteVsBlackSign, Math.Sign(comparer.Compare(white, black)));
    }

    private static (Player Black, Player White) CreateMutualGame(Result result, bool addPairingToWhite)
    {
        var black = new Player();
        var white = new Player();
        var pairing = new Pairing(black, white, 0, "", 0) { Result = result };
        black.Pairings.Add(0, pairing);
        if (addPairingToWhite)
            white.Pairings.Add(0, pairing);
        return (black, white);
    }
}
