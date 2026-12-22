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
using GoCarlos.NET.Models.Egd;
using GoCarlos.NET.Models.Enums;
using System.Reflection;

namespace GoCarlos.NET.Tests.Models;

public class PairingTests
{
    [Fact]
    public void DefaultConstructor_InitializesDefaultProperties()
    {
        var pairing = new Pairing();

        Assert.NotEqual(Guid.Empty, pairing.Guid);
        Assert.Equal(0, pairing.RoundNumber);
        Assert.Equal(0, pairing.BoardNumber);
        Assert.Equal(0, pairing.Handicap);
        Assert.Equal(Result.NONE, pairing.Result);
        Assert.False(pairing.ResultByReferee);
        Assert.Equal("", pairing.Comment);
        Assert.NotEqual(default, pairing.TimeStamp);
        Assert.NotNull(pairing.Black);
        Assert.NotNull(pairing.White);
    }

    [Fact]
    public void RoundOnlyConstructor_PropagatesRoundNumber()
    {
        var pairing = new Pairing(7);

        Assert.Equal(7, pairing.RoundNumber);
        Assert.Equal(Result.NONE, pairing.Result);
        Assert.Equal(0, pairing.BoardNumber);
        Assert.Equal(0, pairing.Handicap);
    }

    [Fact]
    public void FreePairingConstructor_InitializesFreePairing()
    {
        var black = new Player
        {
            Data = new EGD_Data { Name = "Black", Last_Name = "Player" }
        };
        var bye = new Player
        {
            Group = GoCarlos.NET.Models.Enums.Group.Bye,
            Data = new EGD_Data { Name = "Bye", Last_Name = "Player" }
        };

        var pairing = new Pairing(black, bye, 4);

        Assert.Equal(4, pairing.RoundNumber);
        Assert.Same(black, pairing.Black);
        Assert.Same(bye, pairing.White);
        Assert.Equal(Result.BLACK_WON, pairing.Result);
        Assert.Equal("free", pairing.Comment);
        Assert.Equal(0, pairing.Handicap);
        Assert.Equal(0, pairing.BoardNumber);
    }

    [Fact]
    public void NormalConstructor_PropagatesParticipantsHandicapCommentAndRound()
    {
        var black = new Player();
        var white = new Player();

        var pairing = new Pairing(black, white, 9, "Handicap game", 6);

        Assert.Equal(6, pairing.RoundNumber);
        Assert.Same(black, pairing.Black);
        Assert.Same(white, pairing.White);
        Assert.Equal(9, pairing.Handicap);
        Assert.Equal("Handicap game", pairing.Comment);
        Assert.Equal(Result.NONE, pairing.Result);
    }

    [Fact]
    public void Properties_CanBeUpdated()
    {
        var originalBlack = new Player();
        var originalWhite = new Player();
        var pairing = new Pairing(originalBlack, originalWhite, 0, "", 2);
        var newBlack = new Player();
        var newWhite = new Player();
        DateTime timestamp = new(2026, 11, 28, 22, 30, 0);

        pairing.TimeStamp = timestamp;
        pairing.BoardNumber = 5;
        pairing.Black = newBlack;
        pairing.White = newWhite;
        pairing.Handicap = 3;
        pairing.Result = Result.DRAW;
        pairing.ResultByReferee = true;
        pairing.Comment = "Updated";

        Assert.Equal(timestamp, pairing.TimeStamp);
        Assert.Equal(5, pairing.BoardNumber);
        Assert.Same(newBlack, pairing.Black);
        Assert.Same(newWhite, pairing.White);
        Assert.Equal(3, pairing.Handicap);
        Assert.Equal(Result.DRAW, pairing.Result);
        Assert.True(pairing.ResultByReferee);
        Assert.Equal("Updated", pairing.Comment);
        Assert.Equal(2, pairing.RoundNumber);
    }

    [Fact]
    public void Guid_IsUniqueForDifferentPairings()
    {
        var first = new Pairing();
        var second = new Pairing();

        Assert.NotEqual(Guid.Empty, first.Guid);
        Assert.NotEqual(Guid.Empty, second.Guid);
        Assert.NotEqual(first.Guid, second.Guid);
    }

    [Theory]
    [InlineData(Result.BOTH_WON, 1, 1)]
    [InlineData(Result.BLACK_WON, 1, 0)]
    [InlineData(Result.WHITE_WON, 0, 1)]
    [InlineData(Result.DRAW, 0.5, 0.5)]
    [InlineData(Result.BOTH_LOST, 0, 0)]
    [InlineData(Result.NONE, 0, 0)]
    public void GetPairingResult_ReturnsCorrectValuesForEachResult(
        Result result,
        decimal expectedBlackResult,
        decimal expectedWhiteResult
    )
    {
        var black = new Player();
        var white = new Player();
        var pairing = new Pairing(black, white, 0, "", 0)
        {
            Result = result
        };

        Assert.Equal(expectedBlackResult, pairing.GetPairingResult(black));
        Assert.Equal(expectedWhiteResult, pairing.GetPairingResult(white));
    }

    [Fact]
    public void GetPairingResult_UnrelatedPlayerAlwaysReturnsZero()
    {
        var pairing = new Pairing(new Player(), new Player(), 0, "", 0)
        {
            Result = Result.BOTH_WON
        };

        Assert.Equal(0m, pairing.GetPairingResult(new Player()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IsPlayerPaired_ReturnsTrueForEitherParticipant(bool checkWhite)
    {
        var black = new Player();
        var white = new Player();
        var pairing = new Pairing(black, white, 0, "", 0);

        var player = checkWhite ? white : black;

        Assert.True(pairing.IsPlayerPaired(player));
    }

    [Fact]
    public void IsPlayerPaired_ReturnsFalseForNotPairedPlayer()
    {
        var notPaired = new Player();
        var black = new Player();
        var white = new Player();
        var pairing = new Pairing(black, white, 0, "", 0);

        Assert.False(pairing.IsPlayerPaired(notPaired));
    }

    [Fact]
    public void Equals_SameInstanceAndObjectTypeReturnTrue()
    {
        var pairing = new Pairing();

        Assert.True(pairing.Equals((object)pairing));
        Assert.True(pairing.Equals(pairing));
    }

    [Fact]
    public void Equals_DifferentPairingAndNullReturnFalse()
    {
        var first = new Pairing();
        var second = new Pairing();

        Assert.False(first.Equals((object)second));
        Assert.False(first.Equals((object?)null));
        Assert.False(first.Equals("not a pairing"));
        Assert.False(first.Equals((Pairing?)null));
    }

    [Fact]
    public void Equals_DifferentInstancesWithSameGuidReturnTrue()
    {
        var first = new Pairing();
        var second = new Pairing();
        SetPrivateGuid(second, first.Guid);

        Assert.True(first.Equals(second));
        Assert.True(second.Equals(first));
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void EqualityOperators_UseGuidIdentity()
    {
        var first = new Pairing();
        var second = new Pairing();
        SetPrivateGuid(second, first.Guid);

        Assert.NotNull(first);
        Assert.True(first == second);
        Assert.False(first != second);
    }

    [Fact]
    public void HashCode_IsStableForPairingIdentity()
    {
        var pairing = new Pairing();

        Assert.Equal(pairing.GetHashCode(), pairing.GetHashCode());
    }

    [Fact]
    public void ToString_IncludesIdentityAndParticipantNames()
    {
        var black = new Player
        {
            Data = new EGD_Data { Name = "Black", Last_Name = "Player1" }
        };
        var white = new Player
        {
            Data = new EGD_Data { Name = "White", Last_Name = "Player2" }
        };
        var pairing = new Pairing(black, white, 0, "", 3);

        string text = pairing.ToString()!;

        Assert.Contains(pairing.Guid.ToString(), text);
        Assert.Contains("Black", text);
        Assert.Contains("Player1", text);
        Assert.Contains("White", text);
        Assert.Contains("Player2", text);
    }

    private static void SetPrivateGuid(Pairing pairing, Guid guid)
    {
        var field = typeof(Pairing).GetField("uuid", BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(field);
        field!.SetValue(pairing, guid);
    }
}
