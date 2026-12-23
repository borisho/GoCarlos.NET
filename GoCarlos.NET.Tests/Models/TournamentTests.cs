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

using GoCarlos.NET.Exceptions;
using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Egd;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Models.Records;
using GoCarlos.NET.Persistence;
using GoCarlos.NET.Services.Impl;
using Newtonsoft.Json;
using System.Collections.Specialized;
using System.ComponentModel;

namespace GoCarlos.NET.Tests.Models;

public class TournamentTests
{
    readonly Player player;
    readonly Tournament tournament;

    public TournamentTests()
    {
        player = new()
        {
            Data = new()
            {
                Name = "Test",
                Last_Name = "Player",
                Grade = "1d"
            },
            Score = 30m,
            Grade = "1d"
        };
        player.RoundsPlaying.Add(0);
        player.RoundsPlaying.Add(2);

        tournament = new Tournament(3);
        tournament.Players.Add(player);
        tournament.Rounds[0].AddPlayer(player);
    }

    [Fact]
    public void JsonConstructor_UsesDefaultsAndInitializesByePlayer()
    {
        var tournamentFromJson = JsonConvert.DeserializeObject<Tournament>("{}");

        Assert.NotNull(tournamentFromJson);
        Assert.Equal("Turnaj", tournamentFromJson.Name);
        Assert.Empty(tournamentFromJson.Players);
        Assert.Empty(tournamentFromJson.Rounds);
        Assert.Equal(5, tournamentFromJson.NumberOfRounds);
        Assert.Equal(Group.Bye, tournamentFromJson.ByePlayer.Group);
        Assert.Equal(PairingMethod.Cross, tournamentFromJson.TopGroupPairingMethod);
        Assert.Equal(PairingMethod.Random, tournamentFromJson.PairingMethod);
        Assert.Equal(PairingMethod.Weakest, tournamentFromJson.AdditionMethod);
        Assert.True(tournamentFromJson.AvoidSameCityPairing);
        Assert.True(tournamentFromJson.HandicapBasedMm);
        Assert.True(tournamentFromJson.HandicapMaxNine);
        Assert.Equal(2, tournamentFromJson.HandicapReduction);
        Assert.False(tournamentFromJson.CountCurrentRound);
        Assert.Equal(0, tournamentFromJson.CurrentRound);
        Assert.True(tournamentFromJson.AutomaticTopGroupBar);
        Assert.Equal(2M, tournamentFromJson.SuperGroupGap);
        Assert.Equal(29M, tournamentFromJson.TopGroupBar);
        Assert.Equal(0M, tournamentFromJson.BottomGroupBar);
    }

    [Fact]
    public void Rounds_AreReadOnlyAndSequential()
    {
        Assert.Equal(tournament.NumberOfRounds, tournament.Rounds.Count);

        for (int i = 0; i < tournament.Rounds.Count; i++)
            Assert.Equal(i, tournament.Rounds[i].RoundIndex);

        IList<Round> mutableView = Assert.IsType<IList<Round>>(tournament.Rounds, exactMatch: false);
        Assert.Throws<NotSupportedException>(() => mutableView.Add(new(99)));
    }

    [Fact]
    public void RoundCount_ExpansionAddsPlayersAndContractionRemovesRounds()
    {
        tournament.NumberOfRounds = 5;

        Assert.Equal(5, tournament.Rounds.Count);
        Assert.Contains(player, tournament.Rounds[0].Players);
        Assert.Contains(player, tournament.Rounds[3].Players);
        Assert.Contains(player, tournament.Rounds[4].Players);

        tournament.NumberOfRounds = 2;

        Assert.Equal(2, tournament.Rounds.Count);
        Assert.DoesNotContain(player, tournament.Rounds[1].Players);
        Assert.DoesNotContain<sbyte>(3, player.RoundsPlaying);
        Assert.DoesNotContain<sbyte>(4, player.RoundsPlaying);
    }

    [Fact]
    public void UpdatePlayerPlayingRounds_ShouldAddPlayerToCorrectRounds()
    {
        tournament.UpdatePlayerPlayingRounds(player);
        var rounds = tournament.Rounds;

        Assert.Single(rounds[0].Players);
        Assert.Empty(rounds[1].Players);
        Assert.Single(rounds[2].Players);
    }

    [Fact]
    public void UpdatePlayerPlayingRounds_AddsAndRemovesPlayerAcrossAllRounds()
    {
        tournament.NumberOfRounds = 4;
        player.RoundsPlaying.Clear();
        player.RoundsPlaying.Add(1);
        player.RoundsPlaying.Add(3);

        tournament.UpdatePlayerPlayingRounds(player);

        Assert.DoesNotContain(player, tournament.Rounds[0].Players);
        Assert.Contains(player, tournament.Rounds[1].Players);
        Assert.DoesNotContain(player, tournament.Rounds[2].Players);
        Assert.Contains(player, tournament.Rounds[3].Players);
        Assert.Equal<sbyte>([1, 3], player.RoundsPlaying.Order());
    }

    [Theory]
    [InlineData(0, 0, 30)]
    [InlineData(1, 0, 29)]
    [InlineData(10, 0, 20)]
    [InlineData(30, 0, 0)]
    [InlineData(22, 8, 0)]
    [InlineData(4, 1, 25)]
    [InlineData(3, 2, 25)]
    [InlineData(2, 3, 25)]
    [InlineData(1, 4, 25)]
    public void UpdatePairingHandicaps_BasedOnMM_NoHandicapCap_EqualsExpectedValue(
        int expectedHandicap,
        int handicapReduction,
        decimal score
    )
    {
        Player opponent = new()
        {
            Data = new EGD_Data()
            {
                Name = "Opponent",
                Last_Name = "Player"
            },
            Score = 0m
        };
        tournament.Rounds[0].AddPlayer(opponent);

        Pairing? pairing = tournament.Rounds[0]
            .AddPairing(player, opponent, 0, true, false);

        Assert.NotNull(pairing);
        Assert.Equal(30, pairing.Handicap);

        opponent.Score = score;
        tournament.HandicapReduction = handicapReduction;
        tournament.HandicapBasedMm = true;
        tournament.HandicapMaxNine = false;
        tournament.UpdatePairingHandicaps();

        Assert.Equal(expectedHandicap, pairing.Handicap);
    }

    [Theory]
    [InlineData(0, 0, 30)]
    [InlineData(1, 0, 29)]
    [InlineData(9, 0, 20)]
    [InlineData(9, 0, 0)]
    [InlineData(9, 8, 0)]
    [InlineData(4, 1, 25)]
    [InlineData(3, 2, 25)]
    [InlineData(2, 3, 25)]
    [InlineData(1, 4, 25)]
    public void UpdatePairingHandicaps_BasedOnMM_HandicapCap_EqualsExpectedValue(
        int expectedHandicap,
        int handicapReduction,
        decimal score
    )
    {
        Player opponent = new()
        {
            Data = new EGD_Data()
            {
                Name = "Opponent",
                Last_Name = "Player"
            },
            Score = 0m
        };
        tournament.Rounds[0].AddPlayer(opponent);

        Pairing? pairing = tournament.Rounds[0]
            .AddPairing(player, opponent, 0, true, true);

        Assert.NotNull(pairing);
        Assert.Equal(9, pairing.Handicap);

        opponent.Score = score;
        tournament.HandicapReduction = handicapReduction;
        tournament.HandicapBasedMm = true;
        tournament.HandicapMaxNine = true;
        tournament.UpdatePairingHandicaps();

        Assert.Equal(expectedHandicap, pairing.Handicap);
    }

    [Theory]
    [InlineData(0, 0, "1d")]
    [InlineData(1, 0, "1k")]
    [InlineData(10, 0, "10k")]
    [InlineData(30, 0, "30k")]
    [InlineData(22, 8, "30k")]
    [InlineData(4, 1, "5k")]
    [InlineData(3, 2, "5k")]
    [InlineData(2, 3, "5k")]
    [InlineData(1, 4, "5k")]
    public void UpdatePairingHandicaps_BasedOnGrade_NoHandicapCap_EqualsExpectedValue(
        int expectedHandicap,
        int handicapReduction,
        string grade
    )
    {
        Player opponent = new()
        {
            Data = new EGD_Data()
            {
                Name = "Opponent",
                Last_Name = "Player"
            },
            Grade = "30k"
        };
        tournament.Rounds[0].AddPlayer(opponent);

        Pairing? pairing = tournament.Rounds[0]
            .AddPairing(player, opponent, 0, false, false);

        Assert.NotNull(pairing);
        Assert.Equal(30, pairing.Handicap);

        opponent.Grade = grade;
        tournament.HandicapReduction = handicapReduction;
        tournament.HandicapBasedMm = false;
        tournament.HandicapMaxNine = false;
        tournament.UpdatePairingHandicaps();

        Assert.Equal(expectedHandicap, pairing.Handicap);
    }

    [Theory]
    [InlineData(0, 0, "1d")]
    [InlineData(1, 0, "1k")]
    [InlineData(9, 0, "10k")]
    [InlineData(9, 0, "30k")]
    [InlineData(9, 8, "30k")]
    [InlineData(4, 1, "5k")]
    [InlineData(3, 2, "5k")]
    [InlineData(2, 3, "5k")]
    [InlineData(1, 4, "5k")]
    public void UpdatePairingHandicaps_BasedOnGrade_HandicapCap_EqualsExpectedValue(
        int expectedHandicap,
        int handicapReduction,
        string grade
    )
    {
        Player opponent = new()
        {
            Data = new EGD_Data()
            {
                Name = "Opponent",
                Last_Name = "Player"
            },
            Grade = "30k"
        };
        tournament.Rounds[0].AddPlayer(opponent);

        Pairing? pairing = tournament.Rounds[0]
            .AddPairing(player, opponent, 0, false, true);

        Assert.NotNull(pairing);
        Assert.Equal(9, pairing.Handicap);

        opponent.Grade = grade;
        tournament.HandicapReduction = handicapReduction;
        tournament.HandicapBasedMm = false;
        tournament.HandicapMaxNine = true;
        tournament.UpdatePairingHandicaps();

        Assert.Equal(expectedHandicap, pairing.Handicap);
    }

    [Fact]
    public void UpdatePairingHandicaps_DoesNotChangeAlreadyDecidedPairing()
    {
        var opponent = new Player { Grade = "30k" };
        tournament.Rounds[0].AddPlayer(opponent);
        Pairing? pairing = tournament.Rounds[0].AddPairing(player, opponent, 0, false, false);

        Assert.NotNull(pairing);

        pairing.Handicap = 4;
        pairing.Result = Result.DRAW;

        tournament.HandicapReduction = 0;
        tournament.UpdatePairingHandicaps();

        Assert.Equal(4, pairing.Handicap);
    }

    [Theory]
    [InlineData(-100)]
    [InlineData(-10)]
    [InlineData(0)]
    public void AddOrRemoveRounds_ZeroAndLess_ThrowsError(sbyte expectedRounds)
    {
        void act() => tournament.NumberOfRounds = expectedRounds;
        ArgumentException exception = Assert.Throws<ArgumentException>(act);
        Assert.Equal("Number of rounds must be at least 1!", exception.Message);
    }

    [Theory]
    [InlineData(11)]
    [InlineData(55)]
    [InlineData(100)]
    public void AddOrRemoveRounds_ElevenAndMore_ThrowsError(sbyte expectedRounds)
    {
        void act() => tournament.NumberOfRounds = expectedRounds;
        ArgumentException exception = Assert.Throws<ArgumentException>(act);
        Assert.Equal("Number of rounds must be at most 10!", exception.Message);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void AddOrRemoveRounds_ExpectedNumberOfRoundsIsPresent(sbyte expectedRounds)
    {
        tournament.NumberOfRounds = expectedRounds;
        Assert.Equal(expectedRounds, tournament.Rounds.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CalculateCriteria_RoundLessThanOne_ResetsPlayerCriteria(sbyte roundNumber)
    {
        player.Points = 12m;
        player.Score = 13m;
        player.ScoreX = 14m;
        player.SOS = 15m;
        player.SOSOS = 16m;
        player.SODOS = 17m;

        new CriteriaCalculator().Calculate(tournament, roundNumber);

        Assert.Equal(0m, player.Points);
        Assert.Equal(30m, player.Score);
        Assert.Equal(30m, player.ScoreX);
        Assert.Equal(0m, player.SOS);
        Assert.Equal(0m, player.SOSOS);
        Assert.Equal(0m, player.SODOS);
    }

    [Fact]
    public void CalculateCriteria_UnpairedRound_AwardsHalfPointAndUsesStartScoreForTieBreakers()
    {
        new CriteriaCalculator().Calculate(tournament, 1);

        Assert.Equal(0m, player.Points);
        Assert.Equal(30.5m, player.Score);
        Assert.Equal(30m, player.ScoreX);
        Assert.Equal(30m, player.SOS);
        Assert.Equal(0m, player.SODOS);
        Assert.Equal(30m, player.SOSOS);
    }

    [Fact]
    public void CalculateCriteria_PairedRound_CalculatesScoresAndTieBreakersFromOpponent()
    {
        var opponent = new Player
        {
            Data = new EGD_Data { Name = "Opponent", Last_Name = "Player" },
            Grade = "1d"
        };
        tournament.Players.Add(opponent);
        tournament.Rounds[0].AddPlayer(opponent);

        var pairing = tournament.Rounds[0]
            .AddPairing(player, opponent, 0, false, false);
        Assert.NotNull(pairing);
        pairing!.Result = Result.DRAW;

        new CriteriaCalculator().Calculate(tournament, 1);

        Assert.Equal(0.5m, player.Points);
        Assert.Equal(30.5m, player.Score);
        Assert.Equal(30.5m, player.ScoreX);
        Assert.Equal(30.5m, player.SOS);
        Assert.Equal(15.25m, player.SODOS);
        Assert.Equal(30.5m, player.SOSOS);
    }

    [Theory]
    [InlineData(Result.BLACK_WON, 31, 30)]
    [InlineData(Result.DRAW, 30.5, 15)]
    [InlineData(Result.NONE, 30, 0)]
    public void CalculateCriteria_FirstRoundBye_UsesScoreBeforeRoundAndWeightsResult(
    Result result, decimal expectedScore, decimal expectedSodos)
    {
        Pairing pairing = Assert.IsType<Pairing>(tournament.Rounds[0]
            .AddPairing(player, tournament.ByePlayer, 0, false, false));
        pairing.Result = result;
        tournament.ByePlayer.Score = 999m;
        tournament.ByePlayer.SOS = 999m;

        var calculator = new CriteriaCalculator();
        calculator.Calculate(tournament, 0);
        Assert.Equal(0m, player.SOS);
        Assert.Equal(0m, player.SODOS);
        Assert.Equal(0m, player.SOSOS);

        calculator.Calculate(tournament, 1);
        Assert.Equal(expectedScore, player.Score);
        Assert.Equal(30m, player.SOS);
        Assert.Equal(expectedSodos, player.SODOS);
        Assert.Equal(30m, player.SOSOS);
    }

    [Fact]
    public void CalculateCriteria_ByeBetweenGames_UsesHistoricalScoreAndPreservesRealOpponentTieBreaks()
    {
        var opponent = new Player
        {
            Data = new EGD_Data { Name = "Opponent", Last_Name = "Player" },
            Grade = "1d"
        };
        tournament.Players.Add(opponent);
        tournament.Rounds[0].AddPlayer(opponent);
        tournament.Rounds[1].AddPlayer(player);
        tournament.Rounds[2].AddPlayer(player);
        tournament.Rounds[2].AddPlayer(opponent);

        Pairing first = Assert.IsType<Pairing>(tournament.Rounds[0]
            .AddPairing(player, opponent, 0, false, false));
        first.Result = Result.DRAW;
        Assert.NotNull(tournament.Rounds[1].AddPairing(player, tournament.ByePlayer, 0, false, false));
        Pairing last = Assert.IsType<Pairing>(tournament.Rounds[2]
            .AddPairing(player, opponent, 0, false, false));
        last.Result = last.Black == player ? Result.BLACK_WON : Result.WHITE_WON;

        var calculator = new CriteriaCalculator();
        calculator.Calculate(tournament, 1);
        Assert.Equal(30.5m, player.SOS);
        Assert.Equal(15.25m, player.SODOS);
        Assert.Equal(30.5m, player.SOSOS);

        calculator.Calculate(tournament, 2);
        Assert.Equal(31.5m, player.Score);
        Assert.Equal(61.5m, player.SOS);
        Assert.Equal(46m, player.SODOS);
        Assert.Equal(123m, player.SOSOS);

        calculator.Calculate(tournament, 3);
        Assert.Equal(32.5m, player.Score);
        Assert.Equal(92.5m, player.SOS);
        Assert.Equal(77m, player.SODOS);
        Assert.Equal(282.5m, player.SOSOS);
    }

    [Theory]
    [InlineData(Group.SuperGroup, 10, 29, 0, 2, 32)]
    [InlineData(Group.TopGroup, 10, 29, 0, 2, 30)]
    [InlineData(Group.Default, 35, 29, 0, 2, 29)]
    [InlineData(Group.Default, -5, 29, 0, 2, 0)]
    [InlineData(Group.Default, 15, 29, 0, 2, 15)]
    [InlineData(Group.Bye, 30, 29, 0, 2, 0)]
    public void CalculateCriteria_RoundZero_UsesGroupStartScoreAndBounds(
        Group group,
        int startScore,
        int topBar,
        int bottomBar,
        int superGroupGap,
        int expectedScore)
    {
        var participant = new Player { Group = group, StartScore = startScore };
        var instance = new Tournament(1)
        {
            AutomaticTopGroupBar = false,
            TopGroupBar = topBar,
            BottomGroupBar = bottomBar,
            SuperGroupGap = superGroupGap,
            Players = [participant]
        };

        new CriteriaCalculator().Calculate(instance, 0);

        Assert.Equal(expectedScore, participant.Score);
        Assert.Equal(expectedScore, participant.ScoreX);
    }

    [Fact]
    public void CalculateCriteria_AutomaticTopBarUsesHighestDefaultGroupStartScore()
    {
        var first = new Player { Group = Group.Default, StartScore = 26 };
        var second = new Player { Group = Group.Default, StartScore = 31 };
        var topGroup = new Player { Group = Group.TopGroup, StartScore = 12 };
        var instance = new Tournament(1) { Players = [first, second, topGroup] };

        new CriteriaCalculator().Calculate(instance, 0);

        Assert.Equal(31, instance.TopGroupBar);
        Assert.Equal(32m, topGroup.Score);
    }

    [Fact]
    public void CalculateCriteria_AutomaticTopBarWithoutDefaultPlayersUsesBottomPlusOne()
    {
        var participant = new Player { Group = Group.TopGroup, StartScore = 12 };
        var super = new Player { Group = Group.SuperGroup, StartScore = 99 };
        var bye = new Player { Group = Group.Bye, StartScore = 100 };
        var instance = new Tournament(1) { Players = [participant, super, bye] };

        new CriteriaCalculator().Calculate(instance, 0);

        Assert.Equal(1m, instance.TopGroupBar);
        Assert.Equal(2m, participant.Score);
        Assert.Equal(2m, participant.ScoreX);
        Assert.Equal(4m, super.Score);
    }

    [Theory]
    [InlineData(-5, 5.5, 6.5)]
    [InlineData(4, 5.5, 6.5)]
    [InlineData(6, 5, 6)]
    [InlineData(31, 5, 31)]
    public void CalculateCriteria_AutomaticTopBarUsesMaximumOfFloorAndDefaultScore(
        int startScore, decimal bottomBar, decimal expectedTop)
    {
        var normal = new Player { Group = Group.Default, StartScore = startScore };
        var top = new Player { Group = Group.TopGroup, StartScore = 99 };
        var super = new Player { Group = Group.SuperGroup, StartScore = 100 };
        var instance = new Tournament(1)
        {
            BottomGroupBar = bottomBar,
            SuperGroupGap = 2m,
            Players = [normal, top, super]
        };
        var calculator = new CriteriaCalculator();

        calculator.Calculate(instance, 0);
        calculator.Calculate(instance, 0);

        Assert.Equal(expectedTop, instance.TopGroupBar);
        Assert.Equal(Math.Max(bottomBar, Math.Min(expectedTop, startScore)), normal.Score);
        Assert.Equal(expectedTop + 1m, top.Score);
        Assert.Equal(expectedTop + 3m, super.Score);
    }

    [Fact]
    public void CalculateCriteria_EmptyTournamentUsesBottomPlusOne()
    {
        var instance = new Tournament(1) { BottomGroupBar = 5.5m };

        new CriteriaCalculator().Calculate(instance, 0);

        Assert.Equal(6.5m, instance.TopGroupBar);
    }

    [Fact]
    public void CalculateCriteria_AutomaticFloorIsUsedForUnpairedRoundScoresAndTiebreaks()
    {
        var top = new Player { Group = Group.TopGroup };
        var instance = new Tournament(1) { BottomGroupBar = 5m, Players = [top] };

        new CriteriaCalculator().Calculate(instance, 1);

        Assert.Equal(6m, instance.TopGroupBar);
        Assert.Equal(7.5m, top.Score);
        Assert.Equal(7m, top.ScoreX);
        Assert.Equal(7m, top.SOS);
        Assert.Equal(7m, top.SOSOS);
    }

    [Fact]
    public void CalculateCriteria_ManualBarIsNotRecalculated()
    {
        var top = new Player { Group = Group.TopGroup };
        var instance = new Tournament(1)
        {
            AutomaticTopGroupBar = false,
            TopGroupBar = 10m,
            BottomGroupBar = 5m,
            Players = [top]
        };

        new CriteriaCalculator().Calculate(instance, 0);

        Assert.Equal(10m, instance.TopGroupBar);
        Assert.Equal(11m, top.Score);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CalculateCriteria_AutomaticBarOverflowDoesNotChangeBarOrScores(bool bottomOverflows)
    {
        var top = new Player { Group = Group.TopGroup, Score = 12m };
        var instance = new Tournament(1)
        {
            TopGroupBar = 10m,
            BottomGroupBar = bottomOverflows ? decimal.MaxValue : 0m,
            SuperGroupGap = bottomOverflows ? 0m : decimal.MaxValue,
            Players = [top]
        };

        Assert.Throws<OverflowException>(() => new CriteriaCalculator().Calculate(instance, 0));

        Assert.Equal(10m, instance.TopGroupBar);
        Assert.Equal(12m, top.Score);
    }

    [Theory]
    [InlineData(Result.BLACK_WON, 1, 0)]
    [InlineData(Result.WHITE_WON, 0, 1)]
    [InlineData(Result.DRAW, 0.5, 0.5)]
    [InlineData(Result.BOTH_WON, 1, 1)]
    [InlineData(Result.BOTH_LOST, 0, 0)]
    public void CalculateCriteria_PairingResultsUpdatePointsScoresAndTiebreakers(
        Result result,
        decimal expectedPlayerPoints,
        decimal expectedOpponentPoints)
    {
        var opponent = new Player { Grade = "1d", StartScore = 30 };
        tournament.Players.Add(opponent);
        tournament.Rounds[0].AddPlayer(opponent);
        tournament.AutomaticTopGroupBar = false;
        tournament.TopGroupBar = 29;
        tournament.CriteriaSettings = CreateMcMahonCriteria();
        player.ColorBalancer[-1] = 1;
        opponent.ColorBalancer[-1] = -1;

        Pairing? pairing = tournament.Rounds[0].AddPairing(player, opponent, 0, false, false);
        Assert.NotNull(pairing);
        pairing.Result = result;

        new CriteriaCalculator().Calculate(tournament, 1);

        Assert.Equal(expectedPlayerPoints, player.Points);
        Assert.Equal(expectedOpponentPoints, opponent.Points);
        Assert.Equal(29m + expectedPlayerPoints, player.Score);
        Assert.Equal(29m + expectedPlayerPoints, player.ScoreX);
        Assert.Equal(29m + expectedOpponentPoints, opponent.Score);
        Assert.Equal(29m + expectedOpponentPoints, opponent.ScoreX);
        Assert.Equal(opponent.Score, player.SOS);
        Assert.Equal(player.Score, opponent.SOS);
        Assert.Equal(opponent.Score * expectedPlayerPoints, player.SODOS);
        Assert.Equal(player.Score * expectedOpponentPoints, opponent.SODOS);
        Assert.Equal(opponent.SOS, player.SOSOS);
        Assert.Equal(player.SOS, opponent.SOSOS);
    }

    [Fact]
    public void CalculateCriteria_MissingOpponentRoundUsesStartScoreAndOwnSosForTiebreaks()
    {
        tournament.AutomaticTopGroupBar = false;
        tournament.TopGroupBar = 29;
        tournament.CriteriaSettings = CreateMcMahonCriteria();
        new CriteriaCalculator().Calculate(tournament, 2);

        Assert.Equal(30m, player.Score);
        Assert.Equal(29m, player.ScoreX);
        Assert.Equal(58m, player.SOS);
        Assert.Equal(116m, player.SOSOS);
        Assert.Equal(0m, player.SODOS);
    }

    [Fact]
    public void CalculateCriteria_AssignsPlacesAndSharedPlacesFromCriteria()
    {
        var first = new Player { Grade = "1d", StartScore = 20, Rating = 2000 };
        var tied = new Player { Grade = "1d", StartScore = 20, Rating = 1900 };
        var third = new Player { Grade = "1d", StartScore = 19, Rating = 2100 };
        var instance = new Tournament(1)
        {
            AutomaticTopGroupBar = false,
            CriteriaSettings = CreateMcMahonCriteria(),
            Players = [third, tied, first]
        };

        new CriteriaCalculator().Calculate(instance, 0);

        Assert.Equal(1, first.Place);
        Assert.Equal(2, tied.Place);
        Assert.Equal(3, third.Place);
        Assert.False(first.SharedPlace);
        Assert.True(tied.SharedPlace);
        Assert.False(third.SharedPlace);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CalculateCriteria_MutualGameOnlyAffectsIncludedRounds(bool mutualGameFirst)
    {
        Player loser = new() { Grade = "1d", StartScore = 20, Rating = 2000 };
        Player winner = new() { Grade = "1d", StartScore = 20, Rating = 2000 };
        Tournament instance = new(2)
        {
            AutomaticTopGroupBar = false,
            CurrentRound = 1,
            Players = [loser, winner],
            CriteriaSettings = new CriteriaSettings([
                CriteriaSettings.AllCriteriaDict[mutualGameFirst ? CriteriaType.VZP : CriteriaType.RAT],
                CriteriaSettings.AllCriteriaDict[mutualGameFirst ? CriteriaType.RAT : CriteriaType.VZP],
                CriteriaSettings.AllCriteriaDict[CriteriaType.NUL],
                CriteriaSettings.AllCriteriaDict[CriteriaType.NUL],
                CriteriaSettings.AllCriteriaDict[CriteriaType.NUL]
            ])
        };
        instance.Rounds[1].AddPlayer(loser);
        instance.Rounds[1].AddPlayer(winner);
        Pairing pairing = Assert.IsType<Pairing>(instance.Rounds[1].AddPairing(loser, winner, 0, false, false));
        pairing.Result = ReferenceEquals(pairing.Black, winner) ? Result.BLACK_WON : Result.WHITE_WON;
        CriteriaCalculator calculator = new();

        // The current round is excluded, so the later game cannot break the tie.
        calculator.Calculate(instance, instance.CriteriaRound);
        Assert.Equal(1, loser.Place);
        Assert.Equal(2, winner.Place);
        Assert.True(winner.SharedPlace);

        instance.CountCurrentRound = true;
        calculator.Calculate(instance, instance.CriteriaRound);
        Assert.Equal(1, winner.Place);
        Assert.Equal(2, loser.Place);
        Assert.False(loser.SharedPlace);

        // An explicitly requested historical cutoff takes precedence over CriteriaRound.
        calculator.Calculate(instance, 0);
        Assert.Equal(1, loser.Place);
        Assert.Equal(2, winner.Place);
        Assert.True(winner.SharedPlace);
    }

    private static CriteriaSettings CreateMcMahonCriteria()
    {
        return new CriteriaSettings(
        [
            CriteriaSettings.AllCriteriaDict[CriteriaType.MMS],
            CriteriaSettings.AllCriteriaDict[CriteriaType.NUL],
            CriteriaSettings.AllCriteriaDict[CriteriaType.NUL],
            CriteriaSettings.AllCriteriaDict[CriteriaType.NUL],
            CriteriaSettings.AllCriteriaDict[CriteriaType.NUL]
        ]);
    }

    [Fact]
    public void ApplySettings_UpdatesTournamentValues()
    {
        TournamentSettings settings = new(
            "Updated", 2, 1, false, false, 3.5m, 28m, 1m, false, false,
            PairingMethod.Weakest, PairingMethod.Strongest, PairingMethod.Random,
            CriteriaSettings.AllCriteriaDict[CriteriaType.POV],
            CriteriaSettings.AllCriteriaDict[CriteriaType.MMS],
            CriteriaSettings.AllCriteriaDict[CriteriaType.SOS],
            CriteriaSettings.AllCriteriaDict[CriteriaType.SDS],
            CriteriaSettings.AllCriteriaDict[CriteriaType.NUL]);

        tournament.ApplySettings(settings);

        Assert.Equal("Updated", tournament.Name);
        Assert.Equal(2, tournament.NumberOfRounds);
        Assert.Equal(1, tournament.HandicapReduction);
        Assert.Equal(3.5m, tournament.SuperGroupGap);
        Assert.Equal(28m, tournament.TopGroupBar);
        Assert.Equal(1m, tournament.BottomGroupBar);
        Assert.False(tournament.HandicapMaxNine);
        Assert.False(tournament.AutomaticTopGroupBar);
        Assert.False(tournament.AvoidSameCityPairing);
        Assert.False(tournament.HandicapBasedMm);
        Assert.Equal(PairingMethod.Weakest, tournament.TopGroupPairingMethod);
        Assert.Equal(PairingMethod.Strongest, tournament.PairingMethod);
        Assert.Equal(PairingMethod.Random, tournament.AdditionMethod);
        Assert.Same(settings.C1, tournament.CriteriaSettings.Criterias[0]);
        Assert.Same(settings.C2, tournament.CriteriaSettings.Criterias[1]);
        Assert.Same(settings.C3, tournament.CriteriaSettings.Criterias[2]);
        Assert.Same(settings.C4, tournament.CriteriaSettings.Criterias[3]);
        Assert.Same(settings.C5, tournament.CriteriaSettings.Criterias[4]);
    }

    [Fact]
    public void ApplySettings_ExpandsRoundsAndNotifiesOnceAfterCompleteUpdate()
    {
        var criteria = tournament.CriteriaSettings.Criterias;
        List<string> notifications = [];
        List<(TournamentSettings Settings, int RoundCount)> observations = [];
        ((INotifyPropertyChanged)criteria).PropertyChanged += (_, e) =>
        {
            notifications.Add(e.PropertyName!);
            observations.Add((TournamentSettings.FromTournament(tournament), tournament.Rounds.Count));
        };
        criteria.CollectionChanged += (_, e) =>
        {
            notifications.Add(e.Action.ToString());
            observations.Add((TournamentSettings.FromTournament(tournament), tournament.Rounds.Count));
        };
        var repeated = CriteriaSettings.AllCriteriaDict[CriteriaType.SOS];
        TournamentSettings settings = TournamentSettings.FromTournament(tournament) with
        {
            NumberOfRounds = 5,
            Name = "Updated cup",
            HandicapReduction = 4,
            C1 = repeated,
            C2 = repeated
        };

        tournament.ApplySettings(settings);

        Assert.Equal(5, tournament.NumberOfRounds);
        Assert.Equal(5, tournament.Rounds.Count);
        Assert.Contains(player, tournament.Rounds[3].Players);
        Assert.Contains(player, tournament.Rounds[4].Players);
        Assert.Contains<sbyte>(3, player.RoundsPlaying);
        Assert.Contains<sbyte>(4, player.RoundsPlaying);
        Assert.Same(criteria, tournament.CriteriaSettings.Criterias);
        Assert.Same(repeated, criteria[0]);
        Assert.Same(repeated, criteria[1]);
        Assert.Equal(["Item[]", NotifyCollectionChangedAction.Reset.ToString()], notifications);
        Assert.Equal(2, observations.Count);
        Assert.All(observations, observation =>
        {
            Assert.Equal(settings, observation.Settings);
            Assert.Equal(5, observation.RoundCount);
        });
    }

    [Fact]
    public void ApplySettings_ReentrantSettingsChangeIsRejectedBeforeMutation()
    {
        TournamentSettings outer = TournamentSettings.FromTournament(tournament) with { Name = "Outer", NumberOfRounds = 4 };
        TournamentSettings nested = outer with { Name = "Nested", NumberOfRounds = 2 };
        int rejected = 0;
        tournament.CriteriaSettings.Criterias.CollectionChanged += (_, _) =>
        {
            Assert.Throws<InvalidOperationException>(() => tournament.ApplySettings(nested));
            rejected++;
        };

        tournament.ApplySettings(outer);

        Assert.Equal(1, rejected);
        Assert.Equal("Outer", tournament.Name);
        Assert.Equal(4, tournament.NumberOfRounds);
        Assert.Equal(4, tournament.Rounds.Count);
    }

    [Fact]
    public void ApplySettings_NotificationFailureReportsCommittedSettings()
    {
        InvalidOperationException cause = new("subscriber failed");
        tournament.CriteriaSettings.Criterias.CollectionChanged += (_, _) => throw cause;
        TournamentSettings settings = TournamentSettings.FromTournament(tournament) with
        {
            Name = "Committed",
            NumberOfRounds = 2,
            C1 = CriteriaSettings.AllCriteriaDict[CriteriaType.SSS]
        };

        SettingsNotificationException error = Assert.Throws<SettingsNotificationException>(
            () => tournament.ApplySettings(settings));

        Assert.Same(cause, error.InnerException);
        Assert.Equal(settings, TournamentSettings.FromTournament(tournament));
        Assert.Equal(2, tournament.Rounds.Count);
    }

    [Fact]
    public void ApplySettings_ReducingRoundsRemovesResultsAndExpandingDoesNotRestoreThem()
    {
        var opponent = new Player { Grade = "1d" };
        tournament.Players.Add(opponent);
        Round removedRound = tournament.Rounds[2];
        removedRound.AddPlayer(player);
        removedRound.AddPlayer(opponent);
        Pairing pairing = Assert.IsType<Pairing>(removedRound.AddPairing(player, opponent, 0, false, false));
        pairing.Result = Result.DRAW;
        tournament.CurrentRound = 2;

        tournament.ApplySettings(TournamentSettings.FromTournament(tournament) with { NumberOfRounds = 2 });

        Assert.Equal(1, tournament.CurrentRound);
        Assert.Equal(2, tournament.Rounds.Count);
        Assert.Empty(removedRound.Pairings);
        Assert.DoesNotContain<sbyte>(2, player.RoundsPlaying);
        Assert.DoesNotContain<sbyte>(2, opponent.RoundsPlaying);
        Assert.False(player.Pairings.ContainsKey(2));
        Assert.False(opponent.Pairings.ContainsKey(2));

        tournament.ApplySettings(TournamentSettings.FromTournament(tournament) with { NumberOfRounds = 3 });

        Assert.NotSame(removedRound, tournament.Rounds[2]);
        Assert.Empty(tournament.Rounds[2].Pairings);
        Assert.Contains(player, tournament.Rounds[2].Players);
        Assert.Contains(opponent, tournament.Rounds[2].Players);
    }

    [Fact]
    public void ApplySettings_InvalidRounds_DoesNotMutateTournament()
    {
        string originalName = tournament.Name;
        TournamentSettings settings = new(
            "Invalid", 11, 1, false, false, 3.5m, 28m, 1m, false, false,
            PairingMethod.Weakest, PairingMethod.Strongest, PairingMethod.Random,
            CriteriaSettings.AllCriteriaDict[CriteriaType.POV],
            CriteriaSettings.AllCriteriaDict[CriteriaType.MMS],
            CriteriaSettings.AllCriteriaDict[CriteriaType.SOS],
            CriteriaSettings.AllCriteriaDict[CriteriaType.SDS],
            CriteriaSettings.AllCriteriaDict[CriteriaType.NUL]);

        Assert.Throws<ArgumentOutOfRangeException>(() => tournament.ApplySettings(settings));
        Assert.Equal(originalName, tournament.Name);
        Assert.Equal(3, tournament.NumberOfRounds);
    }

    [Fact]
    public void ApplySettings_InvalidName_DoesNotMutateTournament()
    {
        TournamentSettings settings = TournamentSettings.FromTournament(tournament) with
        {
            Name = "    "
        };
        string originalName = tournament.Name;

        Assert.Throws<ArgumentException>(() => tournament.ApplySettings(settings));
        Assert.Equal(originalName, tournament.Name);
    }

    [Fact]
    public void ApplySettings_NegativeHandicapReduction_DoesNotMutateTournament()
    {
        TournamentSettings settings = TournamentSettings.FromTournament(tournament) with
        {
            HandicapReduction = -1
        };
        int originalReduction = tournament.HandicapReduction;

        Assert.Throws<ArgumentOutOfRangeException>(() => tournament.ApplySettings(settings));
        Assert.Equal(originalReduction, tournament.HandicapReduction);
    }

    [Fact]
    public void RemovePlayer_RemovesFromTournamentAndAllRounds()
    {
        foreach (Round r in tournament.Rounds)
            r.AddPlayer(player);

        Assert.False(tournament.RemovePlayer(new()));
        Assert.Contains(player, tournament.Players);
        Assert.All(tournament.Rounds, r => Assert.Contains(player, r.Players));

        Assert.True(tournament.RemovePlayer(player));
        Assert.DoesNotContain(player, tournament.Players);
        Assert.All(tournament.Rounds, r => Assert.DoesNotContain(player, r.Players));
        Assert.False(tournament.RemovePlayer(player));
    }

    [Theory]
    [InlineData(false, 0, 0)]
    [InlineData(true, 0, 1)]
    [InlineData(false, 3, 3)]
    [InlineData(true, 3, 4)]
    public void CriteriaRound_IncludesCurrentRoundOnlyWhenCounted(bool countCurrentRound, sbyte currentRound, sbyte expected)
    {
        Tournament t = new(5) { CountCurrentRound = countCurrentRound, CurrentRound = currentRound };

        Assert.Equal(expected, t.CriteriaRound);
    }

    [Fact]
    public void CriteriaRound_IsNotSerialized()
    {
        string json = JsonConvert.SerializeObject(new Tournament(5) { CountCurrentRound = true });

        Assert.DoesNotContain(nameof(Tournament.CriteriaRound), json);
    }

    [Theory]
    [InlineData(4, 2, 1)]
    [InlineData(2, 3, 2)]
    [InlineData(1, 10, 1)]
    public void ApplySettings_FewerRounds_ClampsCurrentRound(sbyte currentRound, sbyte numberOfRounds, sbyte expected)
    {
        Tournament t = new(5) { CurrentRound = currentRound };

        t.ApplySettings(TournamentSettings.FromTournament(t) with { NumberOfRounds = numberOfRounds });

        Assert.Equal(expected, t.CurrentRound);
        Assert.Equal(numberOfRounds, t.Rounds.Count);
    }

    [Fact]
    public void Deserialize_LastRoundOfLongTournament_KeepsCurrentRound()
    {
        Tournament source = new(10) { CurrentRound = 8 };

        Tournament loaded = TournamentPersistence.Deserialize(
            TournamentPersistence.Serialize(source));

        Assert.Equal((sbyte)8, loaded.CurrentRound);
        Assert.Equal((sbyte)10, loaded.NumberOfRounds);
    }
}
