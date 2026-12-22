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

namespace GoCarlos.NET.Services.Api;

/// <summary>
/// Defines operations for showing a dialog that lets the user select an EGD player.
/// </summary>
public interface IEgdSelectionDialogService
{
    /// <summary>
    /// Shows a player selection dialog for the supplied EGD player collection.
    /// </summary>
    /// <param name="players">The available EGD players from which the user can select.</param>
    /// <returns>
    /// The selected <see cref="EGD_Data"/> when the user confirms a selection;
    /// otherwise <see langword="null"/> when the dialog is cancelled or dismissed.
    /// </returns>
    EGD_Data? ShowSelection(EGD_Data[] players);
}
