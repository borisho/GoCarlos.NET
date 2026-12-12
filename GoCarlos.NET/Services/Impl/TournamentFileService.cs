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
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace GoCarlos.NET.Services.Impl;

public sealed class TournamentFileService : ITournamentFileService
{
    internal static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);
    internal static readonly TimeSpan StaleTempFileTimeout = TimeSpan.FromMinutes(5);
    private const string TempFileSuffix = ".tmp";
    internal const int ProgressStarted = 10;
    internal const int ProgressAtQuarter = 25;
    internal const int ProgressCompleted = 100;

    private readonly Func<string, string, CancellationToken, Task> _writeAsync;
    private readonly TimeSpan _timeout;

    public TournamentFileService(
        Func<string, string, CancellationToken, Task>? writeAsync = null,
        TimeSpan? timeout = null)
    {
        TimeSpan effectiveTimeout = timeout ?? DefaultTimeout;
        if (effectiveTimeout <= TimeSpan.Zero && effectiveTimeout != Timeout.InfiniteTimeSpan)
            throw new ArgumentOutOfRangeException(nameof(timeout), timeout, "Timeout must be positive or infinite.");

        _writeAsync = writeAsync ?? File.WriteAllTextAsync;
        _timeout = effectiveTimeout;
    }

    public async Task<Tournament> LoadTournamentAsync(
        string path,
        IProgress<int>? progress,
        CancellationToken cancellation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        cancellation.ThrowIfCancellationRequested();

        progress?.Report(ProgressStarted);
        return await RunWithTimeoutAsync(async internalToken =>
        {
            progress?.Report(ProgressAtQuarter);
            string json = await File.ReadAllTextAsync(path, internalToken);

            progress?.Report(ProgressAtQuarter * 3);
            Tournament loaded = TournamentPersistence.Deserialize(json);

            internalToken.ThrowIfCancellationRequested();
            progress?.Report(ProgressCompleted);

            return loaded;
        }, cancellation);
    }

    public async Task SaveTournamentAsync(
        Tournament tournament,
        string path,
        IProgress<int>? progress,
        CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(tournament);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        cancellation.ThrowIfCancellationRequested();

        progress?.Report(ProgressStarted);

        TournamentSnapshot snapshot = TournamentPersistence.CreateSnapshot(tournament);
        await RunWithTimeoutAsync(async internalToken =>
        {
            progress?.Report(ProgressAtQuarter);
            string json = TournamentPersistence.Serialize(snapshot.Tournament);

            internalToken.ThrowIfCancellationRequested();
            progress?.Report(ProgressAtQuarter * 3);

            await WriteAtomicallyAsync(path, json, internalToken);
            progress?.Report(ProgressCompleted);
            return true;
        }, cancellation);
    }

    private async Task<T> RunWithTimeoutAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellation)
    {
        using CancellationTokenSource timeout = new(_timeout);
        using CancellationTokenSource linked = CancellationTokenSource
            .CreateLinkedTokenSource(timeout.Token, cancellation);
        return await Task.Run(() => operation(linked.Token), linked.Token);
    }

    private async Task WriteAtomicallyAsync(string path, string content, CancellationToken cancellationToken)
    {
        string fullPath = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(fullPath) ?? throw new IOException("Neplatná cesta k súboru: " + path);
        string tempPrefix = "." + Path.GetFileName(fullPath) + ".";
        string tempPath = Path.Combine(directory, tempPrefix + Guid.NewGuid().ToString("N") + TempFileSuffix);

        DeleteStaleTempFiles(directory, tempPrefix);
        bool targetExisted = File.Exists(fullPath);

        try
        {
            await _writeAsync(tempPath, content, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            ReplaceOrMove(tempPath, fullPath);
        }
        catch (Exception ex)
        {
            if (targetExisted && !File.Exists(fullPath) && File.Exists(tempPath))
                throw new IOException("Pôvodný súbor sa nepodarilo nahradiť. " +
                    "Uložený turnaj zostal v súbore: " + tempPath, ex);

            TryDelete(tempPath);
            throw;
        }
    }

    private static void ReplaceOrMove(string tempPath, string targetPath)
    {
        if (File.Exists(targetPath))
        {
            try
            {
                File.Replace(tempPath, targetPath, destinationBackupFileName: null, ignoreMetadataErrors: true);
                return;
            }
            catch (IOException) when (File.Exists(tempPath) && !File.Exists(targetPath))
            {
            }
        }
        File.Move(tempPath, targetPath, overwrite: true);
    }

    private static void DeleteStaleTempFiles(string directory, string tempPrefix)
    {
        string[] candidates;
        try
        {
            candidates = Directory.GetFiles(directory, tempPrefix + "*" + TempFileSuffix);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        DateTime threshold = DateTime.UtcNow - StaleTempFileTimeout;
        foreach (string candidate in candidates)
        {
            if (!IsOwnTempFileName(Path.GetFileName(candidate), tempPrefix)) continue;
            try
            {
                if (File.GetLastWriteTimeUtc(candidate) < threshold)
                    TryDelete(candidate);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private static bool IsOwnTempFileName(string fileName, string tempPrefix)
    {
        if (fileName.Length <= tempPrefix.Length + TempFileSuffix.Length) return false;
        if (!fileName.StartsWith(tempPrefix, StringComparison.OrdinalIgnoreCase)) return false;
        if (!fileName.EndsWith(TempFileSuffix, StringComparison.OrdinalIgnoreCase)) return false;

        ReadOnlySpan<char> middle = fileName.AsSpan(tempPrefix.Length, fileName.Length - tempPrefix.Length - TempFileSuffix.Length);
        return Guid.TryParseExact(middle, "N", out _);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
