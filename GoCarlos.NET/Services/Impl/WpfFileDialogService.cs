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

public sealed class WpfFileDialogService : IFileDialogService
{
    private const string JsonFilter = "JsonFiles (*.json)|*.json";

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
