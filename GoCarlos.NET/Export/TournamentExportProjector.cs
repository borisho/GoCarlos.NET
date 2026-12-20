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

using GoCarlos.NET.Export.Records;
using GoCarlos.NET.Models;
using GoCarlos.NET.ViewModels;
using System;
using System.Linq;

namespace GoCarlos.NET.Export;

/// <summary>Projects presentation data into immutable values for export formatting.</summary>
public static class TournamentExportProjector
{
    public static TournamentExportInfo ProjectTournament(Tournament tournament)
    {
        ArgumentNullException.ThrowIfNull(tournament);

        return new TournamentExportInfo(
            tournament.Name,
            tournament.CurrentRound,
            tournament.NumberOfRounds,
            tournament.CountCurrentRound,
            [.. tournament.CriteriaSettings.Criterias.Select(criteria => criteria.Type)]);
    }

    public static PlayerExportData ProjectPlayer(PlayerViewModel player)
    {
        ArgumentNullException.ThrowIfNull(player);

        return new PlayerExportData(
            player.Place,
            player.SharedPlace,
            player.FullName,
            player.Club,
            player.Grade,
            player.Gor,
            player.State,
            player.NrW,
            player.PairingBalancer,
            player.Points,
            player.ScoreX,
            player.Score,
            player.SOS,
            player.SOSOS,
            player.SODOS,
            player.EGDPoints,
            player.EGDScore,
            player.EGDScoreX,
            player.EGDSOS,
            player.EGDSOSOS,
            player.EGDSODOS,
            [.. Enumerable.Range(0, 10).Select(player.RoundResult)]);
    }

    public static PairingExportData ProjectPairing(PairingViewModel pairing)
    {
        ArgumentNullException.ThrowIfNull(pairing);

        return new PairingExportData(
            pairing.Board,
            pairing.Black,
            pairing.White,
            pairing.Results,
            pairing.Handicap);
    }
}
