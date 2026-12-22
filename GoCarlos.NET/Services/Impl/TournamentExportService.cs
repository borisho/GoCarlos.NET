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

using GoCarlos.NET.Export;
using GoCarlos.NET.Models;
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.ViewModels;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GoCarlos.NET.Services.Impl;

/// <summary>
/// WPF implementation of <see cref="ITournamentExportService"/> that asks for a <c>.txt</c> file with a
/// <see cref="SaveFileDialog"/> and writes it with <see cref="TournamentExportWriter"/>.
/// </summary>
/// <remarks>
/// Messages are shown through <see cref="INotificationService"/>, so call these methods on the UI thread.
/// </remarks>
public sealed class TournamentExportService : ITournamentExportService
{
    private readonly INotificationService _notificationService;

    /// <summary>
    /// Initializes a new instance of the <see cref="TournamentExportService"/> class.
    /// </summary>
    /// <param name="notificationService">Shows empty-export and file-write messages.</param>
    /// <exception cref="ArgumentNullException"><paramref name="notificationService"/> is <see langword="null"/>.</exception>
    public TournamentExportService(INotificationService notificationService)
    {
        ArgumentNullException.ThrowIfNull(notificationService);
        _notificationService = notificationService;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The players are copied before the file dialog opens. An empty list shows the message "Prázdny wallist!".
    /// </remarks>
    public bool ExportWallist(Tournament tournament, IEnumerable<PlayerViewModel> players)
        => ExportSnapshot(
            players,
            "Prázdny wallist!",
            "nástenku",
            TournamentExportProjector.ProjectPlayer,
            (writer, snapshot) => TournamentExportWriter.WriteWallist(
                writer,
                TournamentExportProjector.ProjectTournament(tournament),
                snapshot));

    /// <inheritdoc/>
    /// <remarks>
    /// The pairings are copied before the file dialog opens. An empty list shows the message "Prázdne párovanie!".
    /// </remarks>
    public bool ExportPairings(Tournament tournament, IEnumerable<PairingViewModel> pairings)
        => ExportSnapshot(
            pairings,
            "Prázdne párovanie!",
            "párovanie",
            TournamentExportProjector.ProjectPairing,
            (writer, snapshot) => TournamentExportWriter.WritePairings(
                writer,
                TournamentExportProjector.ProjectTournament(tournament),
                snapshot));

    /// <inheritdoc/>
    /// <remarks>
    /// The players are copied before the file dialog opens. An empty list shows the message "Prázdny wallist!".
    /// </remarks>
    public bool ExportEgd(Tournament tournament, IEnumerable<PlayerViewModel> players)
        => ExportSnapshot(
            players,
            "Prázdny wallist!",
            "EGD",
            TournamentExportProjector.ProjectPlayer,
            (writer, snapshot) => TournamentExportWriter.WriteEgd(
                writer,
                TournamentExportProjector.ProjectTournament(tournament),
                snapshot));

    /// <summary>Tells the user that there is nothing to export.</summary>
    /// <param name="message">The message to show.</param>
    private void ShowEmpty(string message)
        => _notificationService.ShowMessage(message, "Výpis");

    /// <summary>
    /// Creates a stable snapshot of the supplied items, projects it for export, and writes it to a selected file.
    /// </summary>
    /// <typeparam name="TSource">The type of items to snapshot.</typeparam>
    /// <typeparam name="TExport">The type used to represent an item in the export.</typeparam>
    /// <param name="items">The items to include in the export.</param>
    /// <param name="emptyMessage">The message shown when there are no items to export.</param>
    /// <param name="type">The export type shown in dialog title.</param>
    /// <param name="project">Projects a source item into the export representation.</param>
    /// <param name="write">Writes the projected snapshot to the opened file.</param>
    /// <returns>
    /// <see langword="true"/> when the snapshot was exported; <see langword="false"/> when it is empty
    /// or the file dialog was cancelled.
    /// </returns>
    private bool ExportSnapshot<TSource, TExport>(
        IEnumerable<TSource> items,
        string emptyMessage,
        string type,
        Func<TSource, TExport> project,
        Action<StreamWriter, TExport[]> write)
    {
        TSource[] sourceSnapshot = items as TSource[] ?? [.. items];
        if (sourceSnapshot.Length == 0)
        {
            ShowEmpty(emptyMessage);
            return false;
        }

        TExport[] exportSnapshot = [.. sourceSnapshot.Select(project)];

        SaveFileDialog dialog = new()
        {
            Title = $"Exportovať {type} do",
            DefaultExt = ".txt",
            Filter = "Text documents (.txt)|*.txt"
        };

        if (dialog.ShowDialog() != true)
        {
            return false;
        }

        return TryWriteExport(
            dialog.FileName,
            writer => write(writer, exportSnapshot),
            message => _notificationService.ShowError(message, "Výpis"));
    }

    /// <summary>
    /// Writes the export to a temporary file and replaces the destination only after success.
    /// </summary>
    /// <param name="path">The selected export destination.</param>
    /// <param name="write">Writes the export content to the temporary file.</param>
    /// <param name="showError">Shows an error message when the export fails.</param>
    /// <returns><see langword="true"/> if the destination was replaced, otherwise <see langword="false"/>.</returns>
    internal static bool TryWriteExport(
        string path,
        Action<StreamWriter> write,
        Action<string> showError)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string directory = Path.GetDirectoryName(path) ?? Directory.GetCurrentDirectory();
        string tmpPath = Path.Combine(directory, "." + Path.GetRandomFileName());

        try
        {
            using (FileStream stream = new(tmpPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (StreamWriter writer = new(stream))
            {
                write(writer);
                writer.Flush();
            }

            if (File.Exists(path))
                File.Replace(tmpPath, path, destinationBackupFileName: null);
            else
                File.Move(tmpPath, path);

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            showError("Nepodarilo sa exportovať do súboru!\n\n" + ex.Message);
            return false;
        }
        finally
        {
            try
            {
                if (File.Exists(tmpPath))
                    File.Delete(tmpPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    /// <summary>
    /// Opens the target stream and writes the export, reporting file errors instead of throwing them.
    /// </summary>
    /// <remarks>
    /// Kept separate from the file dialog so that tests can call it with any stream.
    /// Only <see cref="IOException"/> and <see cref="UnauthorizedAccessException"/> are caught.
    /// Other exceptions, such as errors in the export content, are passed on.
    /// </remarks>
    /// <param name="openStream">Opens the stream to write to.</param>
    /// <param name="write">Writes the export content.</param>
    /// <param name="showError">Shows an error message when the file cannot be opened or written.</param>
    /// <returns><see langword="true"/> if the export was written; otherwise <see langword="false"/>.</returns>
    internal static bool TryWriteExport(
        Func<Stream> openStream,
        Action<StreamWriter> write,
        Action<string> showError)
    {
        try
        {
            using Stream stream = openStream();
            using StreamWriter writer = new(stream);
            write(writer);
            writer.Flush();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            showError("Nepodarilo sa exportovať do súboru!\n\n" + ex.Message);
            return false;
        }
    }
}
