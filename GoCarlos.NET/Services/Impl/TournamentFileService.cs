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

/// <summary>
/// Default implementation of <see cref="ITournamentFileService"/> that stores tournaments as UTF-8 JSON files.
/// </summary>
/// <remarks>
/// Each operation runs on a thread-pool thread and is cancelled when the caller's token is cancelled
/// or when the timeout expires (30 seconds by default).
/// Saving writes to a temporary file next to the target and then replaces the target,
/// so a failed save never leaves a half-written tournament file.
/// Loading also recalculates derived player standings and tie-break values.
/// </remarks>
public sealed class TournamentFileService : ITournamentFileService
{
    /// <summary>
    /// The extension of temporary files written during a save.
    /// </summary>
    private const string TempFileSuffix = ".tmp";

    /// <summary>
    /// Progress reported when an operation starts.
    /// </summary>
    internal const int ProgressStarted = 10;

    /// <summary>
    /// Progress step size. The operations report 25 and 75 between start and completion.
    /// </summary>
    internal const int ProgressAtQuarter = 25;

    /// <summary>
    /// Progress reported when an operation completes.
    /// </summary>
    internal const int ProgressCompleted = 100;

    /// <summary>
    /// The time limit used when no timeout is passed to the constructor.
    /// </summary>
    internal static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The age after which a leftover temporary file from an earlier save is deleted.
    /// Younger files are kept because another save may still be using them.
    /// </summary>
    internal static readonly TimeSpan StaleTempFileTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Writes the serialized bytes to a file. Replaceable so tests can simulate slow or failing writes.
    /// </summary>
    private readonly Func<string, ReadOnlyMemory<byte>, CancellationToken, Task> _writeAsync;

    /// <summary>
    /// The time limit for one load or save.
    /// </summary>
    private readonly TimeSpan _timeout;

    /// <summary>
    /// Recalculates derived standings after a tournament is loaded.
    /// </summary>
    private readonly ICriteriaCalculator _criteriaCalculator;

    /// <summary>
    /// Initializes a new instance of the <see cref="TournamentFileService"/> class.
    /// </summary>
    /// <param name="writeAsync">
    /// Writes bytes to a file, or <see langword="null"/> to use <see cref="File.WriteAllBytesAsync(string, ReadOnlyMemory{byte}, CancellationToken)"/>.
    /// Tests use this to simulate slow or failing writes.
    /// </param>
    /// <param name="timeout">
    /// The time limit for one load or save, <see cref="Timeout.InfiniteTimeSpan"/> for no limit,
    /// or <see langword="null"/> to use <see cref="DefaultTimeout"/>.
    /// </param>
    /// <param name="criteriaCalculator">
    /// Recalculates derived standings after a tournament is loaded, or <see langword="null"/> to use
    /// <see cref="CriteriaCalculator"/>.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="timeout"/> is zero or negative but not infinite.
    /// </exception>
    public TournamentFileService(
        Func<string, ReadOnlyMemory<byte>, CancellationToken, Task>? writeAsync = null,
        TimeSpan? timeout = null,
        ICriteriaCalculator? criteriaCalculator = null)
    {
        TimeSpan effectiveTimeout = timeout ?? DefaultTimeout;
        if (effectiveTimeout <= TimeSpan.Zero && effectiveTimeout != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(
                nameof(timeout),
                timeout,
                "Timeout must be positive or infinite.");
        }

        _writeAsync = writeAsync ?? ((path, bytes, token) => File.WriteAllBytesAsync(path, bytes, token));
        _timeout = effectiveTimeout;
        _criteriaCalculator = criteriaCalculator ?? new CriteriaCalculator();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Reading, validation and the criteria calculation all run on a thread-pool thread.
    /// Progress is reported as 10, 25, 75 and 100.
    /// </remarks>
    public async Task<Tournament> LoadTournamentAsync(
        string path,
        IProgress<int>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        cancellationToken.ThrowIfCancellationRequested();

        progress?.Report(ProgressStarted);

        return await RunWithTimeoutAsync(internalToken =>
        {
            progress?.Report(ProgressAtQuarter);
            Tournament loaded = ReadTournament(path, internalToken);

            progress?.Report(ProgressAtQuarter * 3);
            internalToken.ThrowIfCancellationRequested();

            _criteriaCalculator.Calculate(loaded, loaded.CriteriaRound);
            internalToken.ThrowIfCancellationRequested();

            progress?.Report(ProgressCompleted);
            return Task.FromResult(loaded);
        }, cancellationToken);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Validation and serialization run on the calling thread. Only the file write runs on a thread-pool thread.
    /// The bytes are written to a temporary file that then replaces the target. If the replace fails after the
    /// original file was removed, the <see cref="IOException"/> message names the temporary file that still
    /// holds the saved tournament. Progress is reported as 10, 25, 75 and 100.
    /// </remarks>
    public async Task<TournamentJsonSnapshot> SaveTournamentAsync(
        Tournament tournament,
        string path,
        IProgress<int>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tournament);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        cancellationToken.ThrowIfCancellationRequested();

        progress?.Report(ProgressStarted);

        TournamentJsonSnapshot snapshot = TournamentPersistence.CreateSnapshot(tournament);
        await RunWithTimeoutAsync(async internalToken =>
        {
            progress?.Report(ProgressAtQuarter);
            internalToken.ThrowIfCancellationRequested();
            progress?.Report(ProgressAtQuarter * 3);

            await WriteAtomicallyAsync(path, snapshot.Utf8Json, internalToken);
            progress?.Report(ProgressCompleted);
            return true;
        }, cancellationToken);

        return snapshot;
    }

    /// <summary>
    /// Opens the file and deserializes and validates the tournament.
    /// </summary>
    /// <remarks>Blocks while reading, so call it only on a background thread.</remarks>
    /// <param name="path">The path of the tournament file.</param>
    /// <param name="cancellation">Cancels the read between buffered reads.</param>
    /// <returns>The validated tournament, without calculated criteria.</returns>
    private static Tournament ReadTournament(string path, CancellationToken cancellation)
    {
        const int BufferSize = 16 * 1024;
        cancellation.ThrowIfCancellationRequested();

        using FileStream file = new(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 0,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using CancellableReadStream stream = new(file, cancellation);
        using StreamReader reader = new(stream, bufferSize: BufferSize);

        return TournamentPersistence.Deserialize(reader);
    }

    /// <summary>
    /// Runs <paramref name="operation"/> on a thread-pool thread with a token that is cancelled
    /// by <paramref name="cancellation"/> or when the timeout expires.
    /// </summary>
    /// <typeparam name="T">The result type of the operation.</typeparam>
    /// <param name="operation">The work to run. It receives the combined token.</param>
    /// <param name="cancellation">The caller's cancellation token.</param>
    /// <returns>The result of <paramref name="operation"/>.</returns>
    /// <exception cref="OperationCanceledException">
    /// The caller cancelled or the timeout expired.
    /// </exception>
    private async Task<T> RunWithTimeoutAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellation)
    {
        using CancellationTokenSource timeout = new(_timeout);
        using CancellationTokenSource linked = CancellationTokenSource
            .CreateLinkedTokenSource(timeout.Token, cancellation);

        return await Task.Run(() => operation(linked.Token), linked.Token);
    }

    /// <summary>
    /// Writes <paramref name="content"/> to a temporary file in the target folder and then moves it over the target,
    /// so the target is either fully replaced or left unchanged.
    /// </summary>
    /// <remarks>
    /// The temporary file is named <c>.&lt;file name&gt;.&lt;GUID&gt;.tmp</c>. Old temporary files of the same target are
    /// removed first. On failure the temporary file is deleted, unless it is the only remaining copy of the tournament.
    /// </remarks>
    /// <param name="path">The path of the target file.</param>
    /// <param name="content">The UTF-8 JSON bytes to write.</param>
    /// <param name="cancellationToken">Cancels the write before the target is replaced.</param>
    /// <exception cref="IOException">
    /// The path has no folder, the write failed, or the original file was removed but could not be replaced.
    /// In the last case the message names the temporary file that holds the saved tournament.
    /// </exception>
    private async Task WriteAtomicallyAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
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

    /// <summary>
    /// Moves the temporary file to the target path.
    /// </summary>
    /// <remarks>
    /// Uses <see cref="File.Replace(string, string, string?, bool)"/> when the target exists.
    /// If that fails after the target was already removed, it falls back to <see cref="File.Move(string, string, bool)"/>.
    /// </remarks>
    /// <param name="tempPath">The temporary file that holds the new content.</param>
    /// <param name="targetPath">The file to create or replace.</param>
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

    /// <summary>
    /// Deletes temporary files left behind by earlier saves of the same target that are older than
    /// <see cref="StaleTempFileTimeout"/>.
    /// </summary>
    /// <remarks>
    /// Only files whose names match the temporary file pattern are touched. Errors are ignored.
    /// </remarks>
    /// <param name="directory">The folder of the target file.</param>
    /// <param name="tempPrefix">The name prefix of the target's temporary files.</param>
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
            if (!IsOwnTempFileName(Path.GetFileName(candidate), tempPrefix))
            {
                continue;
            }

            try
            {
                if (File.GetLastWriteTimeUtc(candidate) < threshold)
                {
                    TryDelete(candidate);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    /// <summary>
    /// Checks whether <paramref name="fileName"/> is a temporary file created by this service:
    /// the prefix, a 32-digit GUID and the <c>.tmp</c> suffix.
    /// </summary>
    /// <param name="fileName">The file name without folder.</param>
    /// <param name="tempPrefix">The expected name prefix.</param>
    /// <returns>
    /// <see langword="true"/> if the name matches the pattern; otherwise <see langword="false"/>.
    /// </returns>
    private static bool IsOwnTempFileName(string fileName, string tempPrefix)
        => fileName.Length > tempPrefix.Length + TempFileSuffix.Length
            && fileName.StartsWith(tempPrefix, StringComparison.OrdinalIgnoreCase)
            && fileName.EndsWith(TempFileSuffix, StringComparison.OrdinalIgnoreCase)
            && Guid.TryParseExact(
                fileName.AsSpan(
                    tempPrefix.Length,
                    fileName.Length - tempPrefix.Length - TempFileSuffix.Length),
                "N",
                out _);

    /// <summary>Deletes a file, ignoring I/O and access errors.</summary>
    /// <param name="path">The file to delete.</param>
    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
