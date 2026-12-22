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
using GoCarlos.NET.ViewModels;
using System.Diagnostics.Metrics;

namespace GoCarlos.NET.Tests.ViewModels;

public class PairingViewModelTests
{
    // Constructor and selected result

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
            SelectedResult = selectedResult,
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
            SelectedResult = refereeResult,
        };

        Assert.True(pairing.ResultByReferee);

        viewModel.SelectedResult = ordinaryResult;

        Assert.False(pairing.ResultByReferee);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("1-0(!)")]
    [InlineData(null)]
    public void SelectedResult_UnknownValue_IsIgnored(string? value)
    {
        Pairing pairing = CreatePairing(result: Result.WHITE_WON);
        pairing.ResultByReferee = true;
        PairingViewModel viewModel = new(pairing)
        {
            SelectedResult = value!
        };

        Assert.Equal(Result.WHITE_WON, pairing.Result);
        Assert.True(pairing.ResultByReferee);
        Assert.Equal("0-1", viewModel.SelectedResult);
    }

    [Fact]
    public void SelectedResult_SameResult_KeepsRefereeDecision()
    {
        Pairing pairing = CreatePairing(result: Result.BLACK_WON);
        PairingViewModel viewModel = new(pairing)
        {
            RefereeDecision = true,
            SelectedResult = "1-0"
        };

        Assert.True(pairing.ResultByReferee);
        Assert.Equal("1-0(!)", viewModel.Results);
    }

    [Fact]
    public void SelectedResult_ReflectsResultChangedOutsideViewModel()
    {
        Pairing pairing = CreatePairing(result: Result.NONE);
        PairingViewModel viewModel = new(pairing);

        pairing.Result = Result.DRAW;

        Assert.Equal("½-½", viewModel.SelectedResult);
    }

    // Setting results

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

    // Result display and referee decisions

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
    public void RefereeDecision_UpdatesPairingAndResultDisplay()
    {
        Pairing pairing = CreatePairing(result: Result.BLACK_WON);
        PairingViewModel viewModel = new(pairing)
        {
            RefereeDecision = true,
        };

        Assert.True(pairing.ResultByReferee);
        Assert.Equal("1-0(!)", viewModel.Results);

        viewModel.RefereeDecision = false;

        Assert.False(pairing.ResultByReferee);
        Assert.Equal("1-0", viewModel.Results);
    }

    // Pairing labels and handicap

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
            Handicap = value,
        };

        Assert.Equal(expected, pairing.Handicap);
        Assert.Equal(expected.ToString(), viewModel.Handicap);
    }

    // BYE

    [Fact]
    public void ByePairing_FieldsAreReadOnly()
    {
        Player player = CreatePlayer("Alice", "Black", "1d");
        Player bye = new() { Group = Group.Bye };
        Pairing pairing = CreatePairing(player, bye, Result.BLACK_WON);
        PairingViewModel viewModel = new(pairing);

        Assert.True(viewModel.IsByePairing);
        
        viewModel.SelectedResult = "?-?";
        viewModel.SetResult(Result.DRAW);
        viewModel.RefereeDecision = true;

        Assert.Equal(Result.BLACK_WON, pairing.Result);
        Assert.False(pairing.ResultByReferee);
    }

    // Colour swapping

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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SwapColors_ByePairing_IsBlockedAndLeavesPairingUnchanged(bool byeIsWhite)
    {
        Player player = CreatePlayer("Alice", "Black", "1d");
        Player bye = new() { Group = Group.Bye };
        Pairing pairing = byeIsWhite
            ? CreatePairing(player, bye, Result.BLACK_WON)
            : CreatePairing(bye, player, Result.WHITE_WON);
        Player originalBlack = pairing.Black;
        Player originalWhite = pairing.White;
        Result originalResult = pairing.Result;
        PairingViewModel viewModel = new(pairing);

        Assert.True(viewModel.IsByePairing);
        Assert.False(viewModel.SwapColorsCommand.CanExecute(null));

        viewModel.SwapColorsCommand.Execute(null);

        Assert.Same(originalBlack, pairing.Black);
        Assert.Same(originalWhite, pairing.White);
        Assert.Equal(originalResult, pairing.Result);
        Assert.Empty(player.ColorBalancer);
        Assert.Empty(bye.ColorBalancer);
    }

    [Fact]
    public void SwapColors_NormalPairing_CanExecuteAndUpdatesColorBalance()
    {
        Player black = CreatePlayer("Alice", "Black", "1d");
        Player white = CreatePlayer("Bob", "White", "2k");
        PairingViewModel viewModel = new(CreatePairing(black, white));

        Assert.False(viewModel.IsByePairing);
        Assert.True(viewModel.SwapColorsCommand.CanExecute(null));

        viewModel.SwapColorsCommand.Execute(null);

        Assert.Same(white, viewModel.Pairing.Black);
        Assert.Same(black, viewModel.Pairing.White);
        Assert.Equal(-1, white.ColorBalancer[0]);
        Assert.Equal(1, black.ColorBalancer[0]);
    }

    // Equality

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

    // Property notifications

    [Fact]
    public void SelectedResult_RaisesEachNotificationOnce()
    {
        PairingViewModel viewModel = new(CreatePairing());
        List<string?> changedProperties = [];
        viewModel.PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName);

        viewModel.SelectedResult = "1-1";

        Assert.Equal(
            [nameof(PairingViewModel.SelectedResult), nameof(PairingViewModel.RefereeDecision), nameof(PairingViewModel.Results)],
            changedProperties);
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

    // Helpers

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
