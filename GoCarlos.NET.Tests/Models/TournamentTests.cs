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
using GoCarlos.NET.Persistence;
using Newtonsoft.Json;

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

        tournament.CalculateCriteria(roundNumber);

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
        tournament.CalculateCriteria(1);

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

        tournament.CalculateCriteria(1);

        Assert.Equal(0.5m, player.Points);
        Assert.Equal(30.5m, player.Score);
        Assert.Equal(30.5m, player.ScoreX);
        Assert.Equal(30.5m, player.SOS);
        Assert.Equal(15.25m, player.SODOS);
        Assert.Equal(30.5m, player.SOSOS);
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

        instance.CalculateCriteria(0);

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

        instance.CalculateCriteria(0);

        Assert.Equal(31, instance.TopGroupBar);
        Assert.Equal(32m, topGroup.Score);
    }

    [Fact]
    public void CalculateCriteria_AutomaticTopBarWithoutDefaultPlayersUsesZero()
    {
        var participant = new Player { Group = Group.TopGroup, StartScore = 12 };
        var instance = new Tournament(1) { Players = [participant] };

        instance.CalculateCriteria(0);

        Assert.Equal(0, instance.TopGroupBar);
        Assert.Equal(1m, participant.Score);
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

        tournament.CalculateCriteria(1);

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
        tournament.CalculateCriteria(2);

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

        instance.CalculateCriteria(0);

        Assert.Equal(1, first.Place);
        Assert.Equal(2, tied.Place);
        Assert.Equal(3, third.Place);
        Assert.False(first.SharedPlace);
        Assert.True(tied.SharedPlace);
        Assert.False(third.SharedPlace);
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
        tournament.Rounds[0].Pairings = [byePairing, regular];

        tournament.ResetBoardNumbers();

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
        tournament.Rounds[0].Pairings = [lowerRating, higherRating];

        tournament.ResetBoardNumbers();

        Assert.Equal(1, higherRating.BoardNumber);
        Assert.Equal(2, lowerRating.BoardNumber);
    }

    [Fact]
    public void ResetBoardNumbers_EmptyRoundDoesNotAssignAnyBoards()
    {
        tournament.Rounds[0].Pairings.Clear();

        tournament.ResetBoardNumbers();

        Assert.Empty(tournament.Rounds[0].Pairings);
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

        List<Pairing> pairings = tournament.Rounds[0].Pairings;

        foreach (var pairing in expectedOrder)
        {
            pairing.BoardNumber = 99;
            pairings.Add(pairing);
        }

        tournament.ResetBoardNumbers();

        Assert.Equal(expectedOrder, pairings.OrderBy(p => p.BoardNumber));
        Assert.Equal([1, 2, 3, 4], expectedOrder.Select(p => p.BoardNumber));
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
