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

using GoCarlos.NET.Models.Egd;
using GoCarlos.NET.ViewModels;

namespace GoCarlos.NET.Tests.ViewModels;

public class EgdSelectionViewModelTests
{
    [Fact]
    public void Constructor_WithNullPlayers_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new EgdSelectionViewModel(null!));
    }

    [Fact]
    public void SelectPlayer_RequestsCloseWithSelectedItem()
    {
        EGD_Data selectedPlayer = new() { Name = "Test", Last_Name = "Player" };
        EgdSelectionViewModel viewModel = new([selectedPlayer])
        {
            SelectedItem = selectedPlayer
        };
        int closeRequests = 0;
        viewModel.CloseRequested += OnCloseRequested;

        viewModel.SelectPlayerCommand.Execute(null);

        Assert.Same(selectedPlayer, viewModel.SelectedItem);
        Assert.Equal(1, closeRequests);
        viewModel.CloseRequested -= OnCloseRequested;

        void OnCloseRequested(object? sender, EventArgs e) => closeRequests++;
    }

    [Fact]
    public void SelectPlayer_WithNoSelection_IsDisabled()
    {
        EgdSelectionViewModel viewModel = new([new()]);

        Assert.False(viewModel.SelectPlayerCommand.CanExecute(null));
    }
}