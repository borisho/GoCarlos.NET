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

namespace GoCarlos.NET.Tests.Services;

internal sealed class FakeFileDialogService(string? path = FakeFileDialogService.DefaultPath) : IFileDialogService
{
    public const string DefaultPath = "tournament.json";

    public int OpenCount { get; private set; }
    public int SaveCount { get; private set; }

    public string? PickTournamentFileToOpen()
    {
        OpenCount++;
        return path;
    }

    public string? PickTournamentFileToSave()
    {
        SaveCount++;
        return path;
    }
}
