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
using Microsoft.Win32;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace GoCarlos.NET.Services.Impl;

public sealed class TournamentFileService : ITournamentFileService
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public Task<Tournament?> LoadTournamentAsync() => LoadTournamentAsync(null);

    public async Task<Tournament?> LoadTournamentAsync(IProgress<int>? progress)
    {
        OpenFileDialog dialog = new()
        {
            Title = "Načítať turnaj z",
            DefaultExt = ".json",
            Filter = "JsonFiles (*.json)|*.json"
        };

        if (dialog.ShowDialog() != true) return null;

        progress?.Report(10);
        string fileName = dialog.FileName;
        return await Task.Run(() =>
        {
            progress?.Report(25);
            string json = File.ReadAllText(fileName);
            progress?.Report(75);
            Tournament loaded = TournamentPersistence.Deserialize(json);
            progress?.Report(100);
            return loaded;
        });
    }

    public Task SaveTournamentAsync(Tournament tournament) => SaveTournamentAsync(tournament, null);

    public async Task SaveTournamentAsync(Tournament tournament, IProgress<int>? progress)
    {
        SaveFileDialog dialog = new()
        {
            Title = "Uložiť turnaj do",
            DefaultExt = ".json",
            Filter = "JsonFiles (*.json)|*.json"
        };

        if (dialog.ShowDialog() != true) return;

        progress?.Report(10);
        string filename = dialog.FileName;
        using CancellationTokenSource tokenSource = new(Timeout);

        await Task.Run(async () =>
        {
            progress?.Report(25);
            string json = TournamentPersistence.Serialize(tournament);
            progress?.Report(75);
            await File.WriteAllTextAsync(filename, json, tokenSource.Token);
            progress?.Report(100);
        }, tokenSource.Token);
    }
}
