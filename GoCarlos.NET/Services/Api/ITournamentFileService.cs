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
using System;
using System.Threading;
using System.Threading.Tasks;

namespace GoCarlos.NET.Services.Api;


/// <summary>
/// Loads and saves tournaments as JSON files.
/// </summary>
/// <remarks>
/// The file work runs in the background, so the UI stays responsive.
/// Implementations may also stop an operation after a time limit; this is reported as an
/// <see cref="OperationCanceledException"/> even though <c>cancellationToken</c> was not cancelled.
/// </remarks>
public interface ITournamentFileService
{
    /// <summary>
    /// Reads the tournament stored in <paramref name="path"/>, checks that it is valid and calculates its criteria.
    /// </summary>
    /// <param name="path">The path of the tournament file.</param>
    /// <param name="progress">Receives the progress as a percentage from 0 to 100, or <see langword="null"/> to skip reporting.</param>
    /// <param name="cancellationToken">The token used to cancel the load.</param>
    /// <returns>The loaded tournament. It is not connected to the current application state.</returns>
    /// <exception cref="ArgumentException"><paramref name="path"/> is <see langword="null"/>, empty or white space.</exception>
    /// <exception cref="OperationCanceledException">The load was cancelled or took too long.</exception>
    /// <exception cref="Newtonsoft.Json.JsonException">The file is not a valid tournament file.</exception>
    /// <exception cref="System.IO.IOException">The file could not be read.</exception>
    Task<Tournament> LoadTournamentAsync(
        string path,
        IProgress<int>? progress,
        CancellationToken cancellationToken);

    /// <summary>
    /// Saves <paramref name="tournament"/> to <paramref name="path"/>, replacing the file if it exists.
    /// </summary>
    /// <remarks>
    /// The tournament is validated and serialized before the method returns its task, on the calling thread.
    /// After that, changes to the tournament do not affect the saved file.
    /// </remarks>
    /// <param name="tournament">The tournament to save.</param>
    /// <param name="path">The path of the target file.</param>
    /// <param name="progress">Receives the progress as a percentage from 0 to 100, or <see langword="null"/> to skip reporting.</param>
    /// <param name="cancellationToken">The token used to cancel the save.</param>
    /// <returns>The exact snapshot written after the file has been successfully replaced.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tournament"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is <see langword="null"/>, empty or white space.</exception>
    /// <exception cref="OperationCanceledException">The save was cancelled or took too long.</exception>
    /// <exception cref="Newtonsoft.Json.JsonException">The tournament is not valid or could not be serialized.</exception>
    /// <exception cref="System.IO.IOException">The file could not be written.</exception>
    Task<TournamentJsonSnapshot> SaveTournamentAsync(
        Tournament tournament,
        string path,
        IProgress<int>? progress,
        CancellationToken cancellationToken);
}
