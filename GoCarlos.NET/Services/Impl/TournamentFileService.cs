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
using GoCarlos.NET.Models.Records;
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

        using CancellationTokenSource tokenSource = new(Timeout);
        CancellationToken cancellationToken = tokenSource.Token;

        return await Task.Run(async () =>
        {
            progress?.Report(25);
            string json = await File.ReadAllTextAsync(fileName, cancellationToken);

            progress?.Report(75);
            Tournament loaded = TournamentPersistence.Deserialize(json);

            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(100);

            return loaded;
        }, cancellationToken).WaitAsync(cancellationToken);
    }

    public async Task SaveTournamentAsync(Tournament tournament, IProgress<int>? progress)
    {
        ArgumentNullException.ThrowIfNull(tournament);

        SaveFileDialog dialog = CreateSaveFileDialog();
        if (dialog.ShowDialog() != true) return;

        progress?.Report(10);

        TournamentSnapshot snapshot = TournamentPersistence.CreateSnapshot(tournament);
        await SaveSnapshotAsync(snapshot, dialog.FileName, progress);
    }

    private static async Task SaveSnapshotAsync(
        TournamentSnapshot snapshot,
        string filename,
        IProgress<int>? progress)
    {
        using CancellationTokenSource tokenSource = new(Timeout);
        CancellationToken cancellationToken = tokenSource.Token;

        await Task.Run(async () =>
        {
            progress?.Report(25);
            string json = TournamentPersistence.Serialize(snapshot.Tournament);

            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(75);

            await File.WriteAllTextAsync(filename, json, cancellationToken);
            progress?.Report(100);
        }, cancellationToken).WaitAsync(cancellationToken);
    }

    private static SaveFileDialog CreateSaveFileDialog() => new()
    {
        Title = "Uložiť turnaj do",
        DefaultExt = ".json",
        Filter = "JsonFiles (*.json)|*.json"
    };
}
