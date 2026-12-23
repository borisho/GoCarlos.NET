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
using GoCarlos.NET.Services.Impl;
using GoCarlos.NET.ViewModels;

namespace GoCarlos.NET.Tests.ViewModels;

public class PlayerViewModelTests
{
    // Display values

    [Fact]
    public void PlayerProperties_ExposeUnderlyingPlayerValues()
    {
        Player player = CreatePlayer("Alex", "Example", "3k");
        player.Data.Country_Code = "SK";
        player.Data.Club = "Club";
        player.Place = 4;
        player.SharedPlace = true;
        player.Points = 5m;
        player.Score = 6.5m;
        player.ScoreX = 7m;
        player.SOS = 8.5m;
        player.SOSOS = 9m;
        player.SODOS = 10.5m;
        player.Group = Group.TopGroup;
        player.Rating = 1700;

        PlayerViewModel viewModel = new(new Tournament(10), player);

        Assert.Same(player, viewModel.Player);
        Assert.Equal(4, viewModel.Place);
        Assert.Equal("Example Alex", viewModel.FullName);
        Assert.Equal("SK", viewModel.State);
        Assert.Equal("Club", viewModel.Club);
        Assert.Equal("3k", viewModel.Grade);
        Assert.Equal(1700, viewModel.Gor);
        Assert.Equal(Group.TopGroup, viewModel.GroupColor);
        Assert.True(viewModel.SharedPlace);
        Assert.Equal(5m, viewModel.Points);
        Assert.Equal(6.5m, viewModel.Score);
        Assert.Equal(7m, viewModel.ScoreX);
        Assert.Equal(8.5m, viewModel.SOS);
        Assert.Equal(9m, viewModel.SOSOS);
        Assert.Equal(10.5m, viewModel.SODOS);
    }

    [Fact]
    public void GroupColor_SetterUpdatesPlayerAndRaisesItsOwnNotification()
    {
        Player player = CreatePlayer();
        PlayerViewModel viewModel = new(new Tournament(5), player);

        List<string?> changedProperties = [];
        viewModel.PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName);

        viewModel.GroupColor = Group.SuperGroup;

        Assert.Equal(Group.SuperGroup, player.Group);
        Assert.Equal(Group.SuperGroup, viewModel.GroupColor);
        Assert.Contains(nameof(PlayerViewModel.GroupColor), changedProperties);
    }

    // Round results

    [Fact]
    public void RoundResult_ReturnsDashWhenPlayerDoesNotPlayAndQuestionMarkWhenUnpaired()
    {
        Player player = CreatePlayer();
        PlayerViewModel viewModel = new(new Tournament(2), player);
        player.RoundsPlaying.Add(0);

        Assert.Equal("-", viewModel.R2);
        Assert.Equal("?", viewModel.R1);
    }

    [Theory]
    [InlineData(Result.NONE, "?", "?")]
    [InlineData(Result.BLACK_WON, "+", "-")]
    [InlineData(Result.WHITE_WON, "-", "+")]
    [InlineData(Result.DRAW, "=", "=")]
    [InlineData(Result.BOTH_WON, "+", "+")]
    [InlineData(Result.BOTH_LOST, "-", "-")]
    public void RoundResult_FormatsResultForBothPlayers(
        Result result,
        string expectedBlackResult,
        string expectedWhiteResult)
    {
        Player black = CreatePlayer("Black", "Player");
        Player white = CreatePlayer("White", "Player");
        black.Place = 2;
        white.Place = 7;

        Pairing pairing = new(black, white, 3, string.Empty, 0) { Result = result };
        black.RoundsPlaying.Add(0);
        white.RoundsPlaying.Add(0);
        black.Pairings.Add(0, pairing);
        white.Pairings.Add(0, pairing);

        PlayerViewModel blackViewModel = new(new Tournament(10), black);
        PlayerViewModel whiteViewModel = new(new Tournament(10), white);

        Assert.Equal($"7{expectedBlackResult}/b3", blackViewModel.R1);
        Assert.Equal($"2{expectedWhiteResult}/w3", whiteViewModel.R1);
    }

    [Fact]
    public void RoundResult_FormatsOpponentPlaceColorAndZeroHandicap()
    {
        Player black = CreatePlayer("Black", "Player");
        Player white = CreatePlayer("White", "Player");
        black.RoundsPlaying.Add(0);
        black.Place = 1;
        white.Place = 2;

        Pairing pairing = new(black, white, 0, string.Empty, 0) { Result = Result.BLACK_WON };
        black.Pairings.Add(0, pairing);

        PlayerViewModel viewModel = new(new Tournament(1), black);

        Assert.Equal("2+/b", viewModel.R1);
    }

    [Fact]
    public void RoundResult_UsesPlayerGuidIdentityAcrossInstances()
    {
        Player originalBlack = CreatePlayer("Black", "Player");
        Player newBlack = CreatePlayer("Black", "Player");
        SetGuid(newBlack, originalBlack.Guid);
        Player newWhite = CreatePlayer("White", "Player");

        newBlack.Place = 1;
        newWhite.Place = 2;
        Pairing pairing = new(newBlack, newWhite, 0, string.Empty, 0)
        {
            Result = Result.BLACK_WON,
        };
        originalBlack.RoundsPlaying.Add(0);
        originalBlack.Pairings.Add(0, pairing);

        PlayerViewModel viewModel = new(new Tournament(1), originalBlack);

        Assert.Equal("2+/b", viewModel.R1);
    }

    // EGD and criteria values

    [Fact]
    public void EGDScoreProperties_FormatFractionalScoresWithEqualsSuffix()
    {
        Player player = CreatePlayer();
        player.Points = 3.5m;
        player.Score = 4m;
        player.ScoreX = 5.25m;
        player.SOS = 6.5m;
        player.SOSOS = 7m;
        player.SODOS = 8.75m;

        PlayerViewModel viewModel = new(new Tournament(5), player);

        Assert.Equal("3=", viewModel.EGDPoints);
        Assert.Equal("4", viewModel.EGDScore);
        Assert.Equal("5=", viewModel.EGDScoreX);
        Assert.Equal("6=", viewModel.EGDSOS);
        Assert.Equal("7", viewModel.EGDSOSOS);
        Assert.Equal("8=", viewModel.EGDSODOS);
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void NrW_RespectsWhetherCurrentRoundCounts(bool countCurrentRound, int expectedWhites)
    {
        Player player = CreatePlayer();
        player.ColorBalancer.Add(0, 1);
        player.ColorBalancer.Add(1, 1);
        player.ColorBalancer.Add(2, 1);
        Tournament tournament = new(5)
        {
            CurrentRound = 2,
            CountCurrentRound = countCurrentRound,
        };
        PlayerViewModel viewModel = new(tournament, player);

        Assert.Equal(expectedWhites, viewModel.NrW);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void PairingBalancer_RespectsWhetherCurrentRoundCounts(
        bool countCurrentRound,
        int expectedPairingBalance)
    {
        Player player = CreatePlayer();
        player.PairingBalancer.Add(0, 1);
        player.PairingBalancer.Add(1, -1);
        player.PairingBalancer.Add(2, 1);
        Tournament tournament = new(5)
        {
            CurrentRound = 2,
            CountCurrentRound = countCurrentRound,
        };
        PlayerViewModel viewModel = new(tournament, player);

        Assert.Equal(expectedPairingBalance, viewModel.PairingBalancer);
    }

    // Editing and tournament state

    [Fact]
    public void ApplyEdit_RemovingPairedRound_RemovesPairingAndLeavesOpponentUnpaired()
    {
        Tournament tournament = new(2);
        Player black = CreatePlayer("Black");
        Player white = CreatePlayer("White");

        tournament.Players.Add(black);
        tournament.Players.Add(white);
        tournament.Rounds[0].AddPlayer(black);
        tournament.Rounds[0].AddPlayer(white);
        tournament.Rounds[1].AddPlayer(black);
        tournament.Rounds[1].AddPlayer(white);

        Pairing pairing = Assert.IsType<Pairing>(
            tournament.Rounds[0].AddPairing(black, white, 0, true, false));

        PlayerViewModel viewModel = new(tournament, black);
        Player editedPlayer = new(new EGD_Data
        {
            Name = "Black",
            Last_Name = "Player",
            Grade = "1d",
            Gor = "2100",
        }, [1]);

        viewModel.ApplyEdit(editedPlayer, tournament);

        Assert.DoesNotContain<sbyte>(0, black.RoundsPlaying);
        Assert.Contains<sbyte>(1, black.RoundsPlaying);
        Assert.DoesNotContain(pairing, tournament.Rounds[0].Pairings);
        Assert.DoesNotContain(pairing, black.Pairings.Values);
        Assert.DoesNotContain(pairing, white.Pairings.Values);
        Assert.DoesNotContain(black, tournament.Rounds[0].UnpairedPlayers);
        Assert.Contains(white, tournament.Rounds[0].UnpairedPlayers);
    }

    [Fact]
    public void TournamentState_IsSharedWithPlayerViewModel()
    {
        Tournament initialTournament = new(2);
        TournamentState state = new(initialTournament);
        Player player = CreatePlayer();
        PlayerViewModel viewModel = new(state, player);
        Tournament replacement = new(3);

        state.Replace(replacement);

        Assert.Same(state, viewModel.TournamentState);
        Assert.Same(replacement, viewModel.TournamentState.Tournament);
    }

    // Helpers

    private static Player CreatePlayer(
        string name = "Test",
        string lastName = "Player",
        string grade = "1d") => new(new EGD_Data
        {
            Name = name,
            Last_Name = lastName,
            Grade = grade,
            Gor = "2100",
        }, 0);

    private static void SetGuid(Player player, Guid guid)
    {
        var id = typeof(Player).GetField("<Guid>k__BackingField",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        Assert.NotNull(id);
        id!.SetValue(player, guid);
    }
}
