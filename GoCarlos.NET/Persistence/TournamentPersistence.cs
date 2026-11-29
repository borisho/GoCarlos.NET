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
using Newtonsoft.Json;
using System.Linq;

namespace GoCarlos.NET.Persistence;

public static class TournamentPersistence
{
    public static Tournament Deserialize(string json)
    {
        Tournament tournament = JsonConvert.DeserializeObject<Tournament>(json, Utils.JsonSerializerSettings)
            ?? throw new JsonSerializationException("The selected file does not contain a tournament.");

        Validate(tournament);
        return tournament;
    }

    public static string Serialize(Tournament tournament) =>
        JsonConvert.SerializeObject(tournament, Utils.JsonSerializerSettings);

    private static void Validate(Tournament tournament)
    {
        if (tournament.CurrentRound < 0
            || tournament.CurrentRound >= tournament.NumberOfRounds
            || tournament.Rounds.Count != tournament.NumberOfRounds
            || tournament.Players is null
            || tournament.Players.Any(player => player is null)
            || tournament.CriteriaSettings?.Criterias is null
            || tournament.Rounds.Any(round => round is null
                || round.Players is null
                || round.Players.Any(player => player is null)
                || round.Pairings is null
                || round.Pairings.Any(pairing => pairing is null || pairing.Black is null || pairing.White is null)
                || round.UnpairedPlayers is null
                || round.UnpairedPlayers.Any(player => player is null)))
        {
            throw new JsonSerializationException("The tournament file contains invalid tournament or round data.");
        }
    }
}
