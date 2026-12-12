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

namespace GoCarlos.NET.Services.Api;

/// <summary>
/// Abstracts the file pickers used to open and save tournament files.
/// Using an interface keeps view models independent of the UI framework and allows test fakes.
/// </summary>
/// <remarks>
/// Implementations may show modal UI, so they should be called on the UI thread.
/// They only return a path selected by the user. They do not read or write files.
/// </remarks>
public interface IFileDialogService
{
    /// <summary>
    /// Asks the user to select an existing tournament file to load.
    /// </summary>
    /// <returns>
    /// The full path of the selected file, or <see langword="null"/> if the user cancelled the dialog.
    /// </returns>
    string? PickTournamentFileToOpen();

    /// <summary>
    /// Asks the user to choose the file path where the tournament should be saved.
    /// </summary>
    /// <returns>
    /// The full path of the target file, or <see langword="null"/> if the user cancelled the dialog.
    /// The file may not exist yet.
    /// </returns>
    string? PickTournamentFileToSave();
}
