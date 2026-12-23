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
using GoCarlos.NET.Persistence;
using GoCarlos.NET.Services.Api;

namespace GoCarlos.NET.Tests.Services;

internal sealed class FakeTournamentFileService(
    Func<Task<Tournament?>>? loadAsync = null,
    Func<Tournament, Task>? saveAsync = null,
    Func<CancellationToken, Task<Tournament?>>? loadWithTokenAsync = null,
    Func<Tournament, CancellationToken, Task>? saveWithTokenAsync = null) : ITournamentFileService
{
    public List<string> LoadedPaths { get; } = [];
    public List<string> SavedPaths { get; } = [];

    public async Task<Tournament> LoadTournamentAsync(string path, IProgress<int>? progress, CancellationToken cancellationToken)
    {
        LoadedPaths.Add(path);
        Task<Tournament?> load = loadWithTokenAsync?.Invoke(cancellationToken)
            ?? loadAsync?.Invoke()
            ?? Task.FromResult<Tournament?>(null);

        return (await load)!;
    }

    public async Task<TournamentJsonSnapshot> SaveTournamentAsync(
        Tournament tournament,
        string path,
        IProgress<int>? progress,
        CancellationToken cancellationToken)
    {
        SavedPaths.Add(path);
        TournamentJsonSnapshot snapshot = TournamentPersistence.CreateSnapshot(tournament);
        Task? write = saveWithTokenAsync?.Invoke(tournament, cancellationToken)
            ?? saveAsync?.Invoke(TournamentPersistence.Deserialize(snapshot.Json));
        if (write is not null)
            await write;
        return snapshot;
    }
}
