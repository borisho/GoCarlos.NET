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
using Microsoft.Win32;

namespace GoCarlos.NET.Services.Impl;


/// <summary>
/// WPF implementation of <see cref="IFileDialogService"/> that uses the standard
/// <see cref="OpenFileDialog"/> and <see cref="SaveFileDialog"/> to choose JSON tournament files.
/// </summary>
/// <remarks>
/// The dialogs are modal, so call these methods on the UI thread.
/// </remarks>
public sealed class WpfFileDialogService : IFileDialogService
{
    /// <summary>File type filter that shows only <c>*.json</c> files in the dialogs.</summary>
    private const string JsonFilter = "JsonFiles (*.json)|*.json";

    /// <inheritdoc/>
    /// <remarks>Shows an <see cref="OpenFileDialog"/> limited to <c>*.json</c> files.</remarks>
    public string? PickTournamentFileToOpen()
    {
        OpenFileDialog dialog = new()
        {
            Title = "Načítať turnaj z",
            DefaultExt = ".json",
            Filter = JsonFilter
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Shows a <see cref="SaveFileDialog"/> limited to <c>*.json</c> files.
    /// If the user leaves out the extension, <c>.json</c> is added.
    /// </remarks>
    public string? PickTournamentFileToSave()
    {
        SaveFileDialog dialog = new()
        {
            Title = "Uložiť turnaj do",
            DefaultExt = ".json",
            Filter = JsonFilter
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
