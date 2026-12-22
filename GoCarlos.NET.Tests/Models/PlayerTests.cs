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

namespace GoCarlos.NET.Tests.Models;

public class PlayerTests
{
    [Theory]
    [InlineData("", "2100", "1d", 30, 2100)]
    [InlineData("2500", "2500", "1d", 30, 2500)]
    [InlineData("invalid", "invalid", "1d", 30, 2100)]
    [InlineData("", "-900", "30k", 0, -900)]
    public void Constructor_WithEmptyNumericOrInvalidGorInitializesDerivedValues(
        string gor,
        string expectedGor,
        string grade,
        int expectedStartScore,
        int expectedRating)
    {
        var data = new EGD_Data
        {
            Name = "Test",
            Last_Name = "Player",
            Grade = grade,
            Gor = gor
        };

        var player = new Player(data, 3);

        Assert.Same(data, player.Data);
        Assert.Equal(grade, player.Grade);
        Assert.Equal(grade, player.Data.Grade);
        Assert.Equal(expectedGor, player.Data.Gor);
        Assert.Equal(expectedStartScore, player.StartScore);
        Assert.Equal(expectedStartScore, player.Score);
        Assert.Equal(expectedRating, player.Rating);
        Assert.Equal<sbyte>([0, 1, 2], player.RoundsPlaying.Order());
    }

    [Fact]
    public void Constructor_WithExistingRoundsCopiesOnlyTheSetReference()
    {
        var rounds = new HashSet<sbyte> { 1, 3, 5 };
        var data = new EGD_Data
        {
            Name = "Test",
            Last_Name = "Player",
            Grade = "5k",
            Gor = "1600"
        };

        var player = new Player(data, rounds);

        Assert.Same(rounds, player.RoundsPlaying);
        Assert.Same(data, player.Data);

        rounds.Add(7);
        Assert.Contains<sbyte>(7, player.RoundsPlaying);
    }

    [Theory]
    [InlineData("2147483648")]
    [InlineData("999999999999999999999999")]
    [InlineData("NaN")]
    public void Constructor_GorOverflowOrInvalidNumberFallsBackToGradeRating(string gor)
    {
        var data = new EGD_Data
        {
            Grade = "5k",
            Gor = gor
        };

        var player = new Player(data, 0);

        Assert.Equal(1600, player.Rating);
        Assert.Equal(gor, player.Data.Gor);
        Assert.Equal(25, player.StartScore);
    }

    [Theory]
    [InlineData("-900", -900)]
    [InlineData("2100", 2100)]
    [InlineData("999999", 999999)]
    public void Constructor_GorValidIntegerUsesParsedRating(string gor, int expectedRating)
    {
        var data = new EGD_Data
        {
            Grade = "1d",
            Gor = gor
        };

        var player = new Player(data, 0);

        Assert.Equal(expectedRating, player.Rating);
        Assert.Equal(gor, player.Data.Gor);
        Assert.Equal(30, player.StartScore);
    }

    [Fact]
    public void Constructor_WithMultipleRoundsAddsEachRoundWithoutDuplicates()
    {
        var player = new Player(new EGD_Data { Grade = "1d", Gor = "2100" }, 4);

        Assert.Equal(4, player.RoundsPlaying.Count);
        Assert.Contains<sbyte>(0, player.RoundsPlaying);
        Assert.Contains<sbyte>(1, player.RoundsPlaying);
        Assert.Contains<sbyte>(2, player.RoundsPlaying);
        Assert.Contains<sbyte>(3, player.RoundsPlaying);
    }

    [Theory]
    [InlineData("")]
    [InlineData("unknown")]
    [InlineData("1DD")]
    public void Constructor_WithUnknownGradeFallsBackTo30k(string grade)
    {
        var data = new EGD_Data
        {
            Name = "Unknown",
            Grade = grade,
            Gor = ""
        };

        var player = new Player(data, 0);

        Assert.Equal(grade, player.Grade);
        Assert.Equal(0, player.StartScore);
        Assert.Equal(0, player.Score);
        Assert.Equal(-900, player.Rating);
        Assert.Equal("-900", player.Data.Gor);
    }

    [Fact]
    public void GradeSetter_SynchronizesDataAndDerivedValues()
    {
        var data = new EGD_Data { Grade = "30k", Gor = "2200" };
        var player = new Player(data, 0)
        {
            Grade = "2d"
        };

        Assert.Equal("2d", player.Grade);
        Assert.Equal("2d", player.Data.Grade);
        Assert.Equal("31", player.Data.Grade_n);
        Assert.Equal(31, player.StartScore);
    }

    [Fact]
    public void GradeSetter_WithEmptyGorUpdatesRatingFromGrade()
    {
        var data = new EGD_Data { Grade = "30k", Gor = "" };
        var player = new Player(data, 0);
        player.Data.Gor = "";
        player.Grade = "9d";

        Assert.Equal("9d", player.Grade);
        Assert.Equal("38", player.Data.Grade_n);
        Assert.Equal(38, player.StartScore);
        Assert.Equal(2900, player.Rating);
        Assert.Equal("2900", player.Data.Gor);
    }

    [Fact]
    public void GradeSetter_WithExistingGorKeepsExplicitRating()
    {
        var data = new EGD_Data { Grade = "1d", Gor = "2500" };
        var player = new Player(data, 0)
        {
            Grade = "30k"
        };

        Assert.Equal("30k", player.Grade);
        Assert.Equal("0", player.Data.Grade_n);
        Assert.Equal(0, player.StartScore);
        Assert.Equal(2500, player.Rating);
        Assert.Equal("2500", player.Data.Gor);
    }

    [Fact]
    public void FullName_UsesLastNameThenName()
    {
        var player = new Player(new EGD_Data
        {
            Name = "Test",
            Last_Name = "Player"
        }, 0);

        Assert.Equal("Player Test", player.FullName);
    }

    [Fact]
    public void DefaultCollectionsAndScores_HaveExpectedValues()
    {
        var player = new Player();

        Assert.Empty(player.RoundsPlaying);
        Assert.Empty(player.Opponents);
        Assert.Empty(player.Pairings);
        Assert.Empty(player.ColorBalancer);
        Assert.Empty(player.PairingBalancer);
        Assert.Equal(Group.Default, player.Group);
        Assert.Equal("30k", player.Grade);
        Assert.Equal(-900, player.Rating);
        Assert.Equal(0, player.ByeBalancer);
        Assert.False(player.SharedPlace);
        Assert.Equal(0, player.Place);
        Assert.Equal(0m, player.StartScore);
        Assert.Equal(0m, player.Points);
        Assert.Equal(0m, player.Score);
        Assert.Equal(0m, player.ScoreX);
        Assert.Equal(0m, player.SOS);
        Assert.Equal(0m, player.SOSOS);
        Assert.Equal(0m, player.SODOS);
    }

    [Fact]
    public void RoundDictionaries_CanStoreOpponentsPairingsAndBalancers()
    {
        var player = new Player();
        var opponent = new Player();
        var pairing = new Pairing(player, opponent, 0, "", 2);

        player.RoundsPlaying.Add(2);
        player.Opponents.Add(2, opponent);
        player.Pairings.Add(2, pairing);
        player.ColorBalancer.Add(2, 1);
        player.PairingBalancer.Add(2, -1);

        Assert.Contains<sbyte>(2, player.RoundsPlaying);
        Assert.Same(opponent, player.Opponents[2]);
        Assert.Same(pairing, player.Pairings[2]);
        Assert.Equal(1, player.ColorBalancer[2]);
        Assert.Equal(-1, player.PairingBalancer[2]);
    }

    [Fact]
    public void CalculateTotalPlayedWhite_MissingRoundReturnsZeroAtThatRound()
    {
        var player = new Player();

        Assert.Equal(0, player.CalculateTotalPlayedWhite(0));
        Assert.Equal(0, player.CalculateTotalPlayedWhite(5));
    }

    [Fact]
    public void CalculateTotalPlayedWhite_SumsPresentWhiteRoundsThroughRequestedRound()
    {
        var player = new Player();
        player.ColorBalancer.Add(0, -1);
        player.ColorBalancer.Add(1, 1);
        player.ColorBalancer.Add(2, 1);
        player.ColorBalancer.Add(3, -1);

        Assert.Equal(2, player.CalculateTotalPlayedWhite(2));
        Assert.Equal(2, player.CalculateTotalPlayedWhite(3));
        Assert.Equal(1, player.CalculateTotalPlayedWhite(1));
    }

    [Fact]
    public void CalculatePairingBalancer_MissingRoundReturnsZeroAtThatRound()
    {
        var player = new Player();

        Assert.Equal(0, player.CalculatePairingBalancer(0));
        Assert.Equal(0, player.CalculatePairingBalancer(5));
    }

    [Fact]
    public void CalculatePairingBalancer_SumsPresentRoundsThroughRequestedRound()
    {
        var player = new Player();
        player.PairingBalancer.Add(0, -1);
        player.PairingBalancer.Add(1, 1);
        player.PairingBalancer.Add(2, 2);
        player.PairingBalancer.Add(3, -3);

        Assert.Equal(2, player.CalculatePairingBalancer(2));
        Assert.Equal(-1, player.CalculatePairingBalancer(3));
        Assert.Equal(0, player.CalculatePairingBalancer(1));
    }

    [Fact]
    public void Guid_IsUniqueAndHashCodeIsStable()
    {
        var first = new Player();
        var second = new Player();

        Assert.NotEqual(Guid.Empty, first.Guid);
        Assert.NotEqual(first.Guid, second.Guid);
        Assert.Equal(first.GetHashCode(), first.GetHashCode());
    }

    [Fact]
    public void Equals_SameGuidReturnsTrue()
    {
        var player = new Player();

        Assert.True(player.Equals(player));
        Assert.Equal(player.GetHashCode(), player.GetHashCode());
    }

    [Fact]
    public void Equals_DifferentPlayersAndNullReturnFalse()
    {
        var first = new Player();
        var second = new Player();

        Assert.False(first.Equals(second));
        Assert.False(first.Equals(null));
        Assert.False(first.Equals("not a player"));
        Assert.NotEqual(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void Equals_DifferentInstancesWithSameGuidReturnsTrue()
    {
        var first = new Player();
        var second = new Player();
        var guidField = typeof(Player).GetField("<Guid>k__BackingField",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        Assert.NotNull(guidField);
        guidField!.SetValue(second, first.Guid);

        Assert.True(first.Equals(second));
        Assert.True(second.Equals(first));
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void ToString_IncludesIdentityNameGradeAndRating()
    {
        var player = new Player(new EGD_Data
        {
            Name = "Test",
            Last_Name = "Player",
            Grade = "5k",
            Gor = "1600"
        }, 0);

        string text = player.ToString()!;

        Assert.Contains(player.Guid.ToString(), text);
        Assert.Contains("Test", text);
        Assert.Contains("Player", text);
        Assert.Contains("5k", text);
        Assert.Contains("1600", text);
    }
}
