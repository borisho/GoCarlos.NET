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
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.ViewModels;
using System;

namespace GoCarlos.NET.Services.Impl;

/// <summary>
/// Provides a WPF implementation of <see cref="IEgdSelectionDialogService"/>.
/// </summary>
public sealed class WpfEgdSelectionDialogService : IEgdSelectionDialogService
{
    /// <inheritdoc/>
    /// <remarks>
    /// Throws <see cref="ArgumentNullException"/> when <paramref name="players"/> is <see langword="null"/>.
    /// A confirmed window returns the view model's selected EGD player; cancelling it returns <see langword="null"/>.
    /// </remarks>
    public EGD_Data? ShowSelection(EGD_Data[] players)
    {
        ArgumentNullException.ThrowIfNull(players);

        EgdSelectionViewModel viewModel = new(players);
        EgdSelectionWindow window = new(viewModel);

        bool? result = window.ShowDialog();
        return result == true ? viewModel.SelectedItem : null;
    }
}
