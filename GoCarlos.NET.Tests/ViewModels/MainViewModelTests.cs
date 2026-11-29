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

using GoCarlos.NET.Interfaces;
using GoCarlos.NET.Models;
using GoCarlos.NET.ViewModels;

namespace GoCarlos.NET.Tests.ViewModels;

public class MainViewModelTests
{
    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void GoToAndRefreshRound_InvalidRound_DoesNotChangeCurrentRound(sbyte invalidRound)
    {
        MainViewModel viewModel = new();
        viewModel.GoToAndRefreshRound(2);
        viewModel.GoToAndRefreshRound(invalidRound);

        Assert.Equal(2, viewModel.CurrentRoundNumber);
    }

    [Fact]
    public void DeletePairingCommand_DeletesEventSenderInsteadOfSelectedPairing()
    {
        MainViewModel viewModel = new();
        Round round = viewModel.Tournament.Rounds[0];
        Player[] players =
        [
            CreatePlayer("Alice", "Black"),
            CreatePlayer("Bob", "White"),
            CreatePlayer("Carol", "Green"),
            CreatePlayer("Dave", "Brown"),
        ];

        foreach (Player player in players)
        {
            viewModel.Tournament.Players.Add(player);
            round.AddPlayer(player);
        }

        Pairing senderPairing = Assert.IsType<Pairing>(round.AddPairing(players[0], players[1], 0, true, false));
        Pairing selectedPairing = Assert.IsType<Pairing>(round.AddPairing(players[2], players[3], 0, true, false));
        viewModel.GoToAndRefreshRound(0);

        PairingViewModel senderViewModel = viewModel.PairingData.Cast<PairingViewModel>()
            .Single(pairing => ReferenceEquals(pairing.Pairing, senderPairing));
        viewModel.SelectedPairing = viewModel.PairingData.Cast<PairingViewModel>()
            .Single(pairing => ReferenceEquals(pairing.Pairing, selectedPairing));

        senderViewModel.DeletePairingCommand.Execute(new FakeCloseable());

        Assert.DoesNotContain(senderPairing, round.Pairings);
        Assert.Contains(selectedPairing, round.Pairings);
    }

    private static Player CreatePlayer(string name, string lastName) => new(new EGD_Data
    {
        Name = name,
        Last_Name = lastName,
        Grade = "1d",
        Gor = "2100",
    }, 5);

    private sealed class FakeCloseable : ICloseable
    {
        public void Close() { }
    }
}
