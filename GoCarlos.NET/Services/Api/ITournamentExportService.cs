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
using GoCarlos.NET.ViewModels;
using System.Collections.Generic;

namespace GoCarlos.NET.Services.Api;

/// <summary>
/// Exports tournament standings and pairings to text files.
/// </summary>
/// <remarks>
/// Implementations may ask the user for the target file and show messages, so call them on the UI thread.
/// Problems such as an empty list or a failed write are reported to the user, not thrown.
/// </remarks>
public interface ITournamentExportService
{
    /// <summary>
    /// Exports the wallist: the standings table with each player's round results and tiebreak criteria.
    /// </summary>
    /// <param name="tournament">The tournament that supplies the name, the current round and the criteria settings.</param>
    /// <param name="players">The players to export, in standings order.</param>
    /// <returns>
    /// <see langword="true"/> if the file was written; <see langword="false"/> if there are no players,
    /// the user cancelled, or the file could not be written.
    /// </returns>
    bool ExportWallist(Tournament tournament, IEnumerable<PlayerViewModel> players);

    /// <summary>
    /// Exports the pairings of the current round, with board numbers and handicaps. Results are included
    /// only when the tournament is set to count the current round; otherwise each result is exported as none.
    /// </summary>
    /// <param name="tournament">The tournament that supplies the name and the current round.</param>
    /// <param name="pairings">The pairings to export, in board order.</param>
    /// <returns>
    /// <see langword="true"/> if the file was written; <see langword="false"/> if there are no pairings,
    /// the user cancelled, or the file could not be written.
    /// </returns>
    bool ExportPairings(Tournament tournament, IEnumerable<PairingViewModel> pairings);


    /// <summary>
    /// Exports the results in the European Go Database (EGD) format for rating submission.
    /// </summary>
    /// <param name="tournament">The tournament that supplies the name and the criteria settings.</param>
    /// <param name="players">The players to export, in standings order.</param>
    /// <returns>
    /// <see langword="true"/> if the file was written; <see langword="false"/> if there are no players,
    /// the user cancelled, or the file could not be written.
    /// </returns>
    bool ExportEgd(Tournament tournament, IEnumerable<PlayerViewModel> players);
}
