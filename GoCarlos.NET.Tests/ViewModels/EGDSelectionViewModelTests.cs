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

using CommunityToolkit.Mvvm.Messaging;
using GoCarlos.NET.Messages;
using GoCarlos.NET.Models;
using GoCarlos.NET.ViewModels;

namespace GoCarlos.NET.Tests.ViewModels;

public class EGDSelectionViewModelTests
{
    [Fact]
    public void SelectPlayer_SendsPlayerMessageAndRequestsClose()
    {
        object recipient = new();
        EGD_Data? receivedPlayer = null;
        EGD_Data selectedPlayer = new() { Name = "Test", Last_Name = "Player" };
        EGDSelectionViewModel viewModel = new([selectedPlayer])
        {
            SelectedItem = selectedPlayer
        };
        int closeRequests = 0;
        viewModel.CloseRequested += OnCloseRequested;

        WeakReferenceMessenger messenger = WeakReferenceMessenger.Default;
        messenger.Register<EGDSelectionMessage>(recipient, (_, message) => receivedPlayer = message.Value);

        try
        {
            viewModel.SelectPlayerCommand.Execute(null);

            Assert.Same(selectedPlayer, receivedPlayer);
            Assert.Equal(1, closeRequests);
        }
        finally
        {
            messenger.UnregisterAll(recipient);
            viewModel.CloseRequested += OnCloseRequested;
        }

        void OnCloseRequested(object? sender, EventArgs e) => closeRequests++;
    }

    [Fact]
    public void SelectPlayer_WithNoSelection_IsDisabled()
    {
        EGDSelectionViewModel viewModel = new([new()]);

        Assert.False(viewModel.SelectPlayerCommand.CanExecute(null));
    }
}