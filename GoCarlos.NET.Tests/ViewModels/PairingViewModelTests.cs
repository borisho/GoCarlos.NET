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
using GoCarlos.NET.ViewModels;

namespace GoCarlos.NET.Tests.ViewModels;

public class PairingViewModelTests
{
    [Theory]
    [InlineData(Result.NONE, "?-?")]
    [InlineData(Result.BLACK_WON, "1-0")]
    [InlineData(Result.WHITE_WON, "0-1")]
    [InlineData(Result.BOTH_WON, "1-1")]
    [InlineData(Result.BOTH_LOST, "0-0")]
    [InlineData(Result.DRAW, "½-½")]
    public void Constructor_MapsPairingResultToSelection(Result result, string expectedSelection)
    {
        Pairing pairing = CreatePairing(result: result);

        PairingViewModel viewModel = new(pairing);

        Assert.Same(pairing, viewModel.Pairing);
        Assert.Equal(expectedSelection, viewModel.SelectedResult);
    }

    [Theory]
    [InlineData("1-0", Result.BLACK_WON)]
    [InlineData("0-1", Result.WHITE_WON)]
    [InlineData("1-1", Result.BOTH_WON)]
    [InlineData("0-0", Result.BOTH_LOST)]
    [InlineData("½-½", Result.DRAW)]
    [InlineData("?-?", Result.NONE)]
    public void SelectedResult_UpdatesPairingResult(string selectedResult, Result expectedResult)
    {
        Pairing pairing = CreatePairing();
        PairingViewModel viewModel = new(pairing)
        {
            SelectedResult = selectedResult
        };

        Assert.Equal(expectedResult, pairing.Result);
        Assert.Equal(selectedResult, viewModel.SelectedResult);
    }

    [Theory]
    [InlineData("1-1", "1-0")]
    [InlineData("1-1", "0-1")]
    [InlineData("1-1", "½-½")]
    [InlineData("1-1", "?-?")]
    [InlineData("0-0", "1-0")]
    [InlineData("0-0", "0-1")]
    [InlineData("0-0", "½-½")]
    [InlineData("0-0", "?-?")]
    public void SelectedResult_SwitchingFromRefereeResultClearsRefereeDecision(
        string refereeResult,
        string ordinaryResult)
    {
        Pairing pairing = CreatePairing();
        PairingViewModel viewModel = new(pairing)
        {
            SelectedResult = refereeResult
        };

        Assert.True(pairing.ResultByReferee);

        viewModel.SelectedResult = ordinaryResult;

        Assert.False(pairing.ResultByReferee);
    }

    [Theory]
    [InlineData(Result.BLACK_WON, "1-0", false)]
    [InlineData(Result.WHITE_WON, "0-1", false)]
    [InlineData(Result.BOTH_WON, "1-1", true)]
    [InlineData(Result.BOTH_LOST, "0-0", true)]
    [InlineData(Result.DRAW, "½-½", false)]
    [InlineData(Result.NONE, "?-?", false)]
    public void SetResult_UpdatesPairingSelectionAndRefereeDecision(
        Result result,
        string expectedSelection,
        bool expectedRefereeDecision)
    {
        Pairing pairing = CreatePairing();
        pairing.ResultByReferee = true;
        PairingViewModel viewModel = new(pairing);

        viewModel.SetResult(result);

        Assert.Equal(result, pairing.Result);
        Assert.Equal(expectedSelection, viewModel.SelectedResult);
        Assert.Equal(expectedRefereeDecision, pairing.ResultByReferee);
    }

    [Theory]
    [InlineData(Result.NONE, false, "?-?")]
    [InlineData(Result.BLACK_WON, false, "1-0")]
    [InlineData(Result.BLACK_WON, true, "1-0(!)")]
    [InlineData(Result.WHITE_WON, false, "0-1")]
    [InlineData(Result.WHITE_WON, true, "0-1(!)")]
    [InlineData(Result.BOTH_WON, false, "1-1(!)")]
    [InlineData(Result.BOTH_LOST, false, "0-0(!)")]
    [InlineData(Result.DRAW, false, "½-½")]
    [InlineData(Result.DRAW, true, "½-½(!)")]
    public void Results_FormatsPairingOutcomeAndRefereeMark(
        Result result,
        bool refereeDecision,
        string expected)
    {
        Pairing pairing = CreatePairing(result: result);
        pairing.ResultByReferee = refereeDecision;

        PairingViewModel viewModel = new(pairing);

        Assert.Equal(expected, viewModel.Results);
    }

    [Fact]
    public void PlayerLabels_BoardAndHandicapReflectPairing()
    {
        Pairing pairing = CreatePairing(handicap: 3);
        pairing.BoardNumber = 4;

        PairingViewModel viewModel = new(pairing);

        Assert.Equal(4, viewModel.Board);
        Assert.Equal("Black, Alice (1d)", viewModel.Black);
        Assert.Equal("White, Bob (2k)", viewModel.White);
        Assert.Equal("3", viewModel.Handicap);
    }

    [Fact]
    public void PlayerLabels_ShowByeForByePlayer()
    {
        Player black = CreatePlayer("Alice", "Black", "1d");
        Player bye = new() { Group = Group.Bye };
        PairingViewModel viewModel = new(CreatePairing(black, bye));

        Assert.Equal("Black, Alice (1d)", viewModel.Black);
        Assert.Equal("BYE", viewModel.White);
    }

    [Theory]
    [InlineData("5", 5)]
    [InlineData("invalid", 0)]
    [InlineData("-1", 0)]
    [InlineData("-999", 0)]
    public void Handicap_SetValueUpdatesPairing(string value, int expected)
    {
        Pairing pairing = CreatePairing(handicap: 2);
        PairingViewModel viewModel = new(pairing)
        {
            Handicap = value
        };

        Assert.Equal(expected, pairing.Handicap);
        Assert.Equal(expected.ToString(), viewModel.Handicap);
    }

    [Theory]
    [InlineData(Result.BLACK_WON, Result.WHITE_WON, "0-1")]
    [InlineData(Result.WHITE_WON, Result.BLACK_WON, "1-0")]
    public void SwapColors_UpdatesSelectedResultAndPreservesRefereeDecision(
        Result initialResult,
        Result expectedResult,
        string expectedSelection)
    {
        Pairing pairing = CreatePairing(result: initialResult);
        pairing.ResultByReferee = true;
        PairingViewModel viewModel = new(pairing);

        viewModel.SwapColorsCommand.Execute(null);

        Assert.Equal(expectedResult, pairing.Result);
        Assert.Equal(expectedSelection, viewModel.SelectedResult);
        Assert.True(pairing.ResultByReferee);
    }

    [Fact]
    public void RefereeDecision_UpdatesPairingAndResultDisplay()
    {
        Pairing pairing = CreatePairing(result: Result.BLACK_WON);
        PairingViewModel viewModel = new(pairing)
        {
            RefereeDecision = true
        };

        Assert.True(pairing.ResultByReferee);
        Assert.Equal("1-0(!)", viewModel.Results);

        viewModel.RefereeDecision = false;

        Assert.False(pairing.ResultByReferee);
        Assert.Equal("1-0", viewModel.Results);
    }

    [Fact]
    public void Equality_UsesUnderlyingPairing()
    {
        Pairing pairing = CreatePairing();
        PairingViewModel first = new(pairing);
        PairingViewModel samePairing = new(pairing);
        PairingViewModel anotherPairing = new(CreatePairing());

        Assert.Equal(first, samePairing);
        Assert.Equal(first.GetHashCode(), samePairing.GetHashCode());
        Assert.True(first == samePairing);
        Assert.False(first != samePairing);
        Assert.NotEqual(first, anotherPairing);
        Assert.True(first != anotherPairing);
        Assert.False(first.Equals(null));
        Assert.False(first.Equals(new object()));
    }

    [Fact]
    public void SetResult_RaisesAffectedPropertyNotifications()
    {
        PairingViewModel viewModel = new(CreatePairing());
        List<string?> changedProperties = [];
        viewModel.PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName);

        viewModel.SetResult(Result.BOTH_WON);

        Assert.Contains(nameof(PairingViewModel.SelectedResult), changedProperties);
        Assert.Contains(nameof(PairingViewModel.RefereeDecision), changedProperties);
        Assert.Contains(nameof(PairingViewModel.Results), changedProperties);
    }

    [Theory]
    [InlineData(Result.BLACK_WON, "1-0", false, "1-0")]
    [InlineData(Result.WHITE_WON, "0-1", false, "0-1")]
    [InlineData(Result.BOTH_WON, "1-1", true, "1-1(!)")]
    [InlineData(Result.BOTH_LOST, "0-0", true, "0-0(!)")]
    [InlineData(Result.DRAW, "½-½", false, "½-½")]
    [InlineData(Result.NONE, "?-?", false, "?-?")]
    public void SetResult_UpdatesDisplayStateConsistently(
        Result result,
        string expectedSelection,
        bool expectedRefereeDecision,
        string expectedResults)
    {
        Pairing pairing = CreatePairing();
        PairingViewModel viewModel = new(pairing);

        viewModel.SetResult(result);

        Assert.Equal(expectedSelection, viewModel.SelectedResult);
        Assert.Equal(expectedRefereeDecision, viewModel.RefereeDecision);
        Assert.Equal(expectedRefereeDecision, pairing.ResultByReferee);
        Assert.Equal(expectedResults, viewModel.Results);
    }

    private static Pairing CreatePairing(
        Player? black = null,
        Player? white = null,
        Result result = Result.NONE,
        int handicap = 0) => new(
            black ?? CreatePlayer("Alice", "Black", "1d"),
            white ?? CreatePlayer("Bob", "White", "2k"),
            handicap,
            string.Empty,
            0)
        {
            Result = result,
        };

    private static Player CreatePlayer(string name, string lastName, string grade) => new(new EGD_Data
    {
        Name = name,
        Last_Name = lastName,
        Grade = grade,
        Gor = "2100",
    }, 0);
}
