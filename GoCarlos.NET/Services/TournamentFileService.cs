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
using Microsoft.Win32;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace GoCarlos.NET.Services;

public sealed class TournamentFileService : ITournamentFileService
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public async Task<Tournament?> LoadTournamentAsync()
    {
        OpenFileDialog dialog = new()
        {
            Title = "Načítať turnaj z",
            DefaultExt = ".json",
            Filter = "JsonFiles (*.json)|*.json"
        };

        if (dialog.ShowDialog() != true) return null;

        string fileName = dialog.FileName;
        return await Task.Run(() =>
        {
            string json = File.ReadAllText(fileName);
            return TournamentPersistence.Deserialize(json);
        });
    }

    public async Task SaveTournamentAsync(Tournament tournament)
    {
        SaveFileDialog dialog = new()
        {
            Title = "Uložiť turnaj do",
            DefaultExt = ".json",
            Filter = "JsonFiles (*.json)|*.json"
        };

        if (dialog.ShowDialog() != true) return;

        string filename = dialog.FileName;
        using CancellationTokenSource tokenSource = new(Timeout);

        await Task.Run(async () =>
        {
            string json = TournamentPersistence.Serialize(tournament);
            await File.WriteAllTextAsync(filename, json, tokenSource.Token);
        }, tokenSource.Token);
    }
}
