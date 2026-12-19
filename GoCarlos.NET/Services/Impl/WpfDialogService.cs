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

using GoCarlos.NET.Services.Api;
using GoCarlos.NET.ViewModels;
using System;

namespace GoCarlos.NET.Services.Impl;

/// <summary>
/// WPF implementation of <see cref="IDialogService"/> that opens application windows.
/// </summary>
public sealed class WpfDialogService : IDialogService
{
    /// <inheritdoc/>
    /// <remarks>
    /// Throws <see cref="ArgumentNullException"/> when <paramref name="viewModel"/> is <see langword="null"/>.
    /// </remarks>
    public void ShowPlayerDialog(PlayerWindowViewModel viewModel, string title, bool modal)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        PlayerWindow window = new(viewModel)
        {
            Title = title
        };

        if (modal)
        {
            window.ShowDialog();
        }
        else
        {
            window.Show();
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Throws <see cref="ArgumentNullException"/> when <paramref name="viewModel"/> is <see langword="null"/>.
    /// </remarks>
    public void ShowPairingDialog(PairingViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        PairingWindow window = new()
        {
            DataContext = viewModel
        };

        window.ShowDialog();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Throws <see cref="ArgumentNullException"/> when <paramref name="viewModel"/> is <see langword="null"/>.
    /// </remarks>
    public void ShowSettingsDialog(SettingsViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        SettingsWindow window = new(viewModel);
        window.ShowDialog();
    }
}
