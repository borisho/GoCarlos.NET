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
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Models.Records;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace GoCarlos.NET.Persistence;

public static class TournamentPersistence
{
    public static TournamentSnapshot CreateSnapshot(Tournament tournament)
    {
        ArgumentNullException.ThrowIfNull(tournament);
        Validate(tournament);
        return new(SerializeToUtf8(tournament));
    }

    public static Tournament Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using StringReader reader = new(json);
        return Deserialize(reader);
    }

    public static Tournament Deserialize(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);

        JsonSerializer serializer = JsonSerializer.Create(Utils.JsonSerializerSettings);
        serializer.CheckAdditionalContent = true;

        using JsonTextReader jsonReader = new(reader) { CloseInput = false };
        Tournament tournament = serializer.Deserialize<Tournament>(jsonReader)
            ?? throw new JsonSerializationException("The selected file does not contain a tournament.");

        ValidateStructure(tournament);
        IndexPlayerPairings(tournament);
        ValidateReferences(tournament);
        return tournament;
    }

    public static string Serialize(Tournament tournament) =>
        JsonConvert.SerializeObject(tournament, Utils.JsonSerializerSettings);

    public static ReadOnlyMemory<byte> SerializeToUtf8(Tournament tournament)
    {
        ArgumentNullException.ThrowIfNull(tournament);

        MemoryStream buffer = new();
        using (StreamWriter writer = new(buffer, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            bufferSize: 16 * 1024, leaveOpen: true))
        using (JsonTextWriter jsonWriter = new(writer) { CloseOutput = false })
        {
            JsonSerializer.Create(Utils.JsonSerializerSettings).Serialize(jsonWriter, tournament);
        }

        return buffer.GetBuffer().AsMemory(0, (int)buffer.Length);
    }

    private static void IndexPlayerPairings(Tournament tournament)
    {
        for (int i = 0; i < tournament.Rounds.Count; i++)
        {
            sbyte roundIndex = (sbyte)i;
            foreach (Pairing pairing in tournament.Rounds[i].Pairings)
            {
                pairing.Black.Opponents.TryAdd(roundIndex, pairing.White);
                pairing.Black.Pairings.TryAdd(roundIndex, pairing);
                pairing.White.Opponents.TryAdd(roundIndex, pairing.Black);
                pairing.White.Pairings.TryAdd(roundIndex, pairing);
            }
        }
    }

    private static void Validate(Tournament tournament)
    {
        ValidateStructure(tournament);
        ValidateReferences(tournament);
    }

    private static void ValidateStructure(Tournament tournament)
    {
        if (tournament.NumberOfRounds is < 1 or > 10)
        {
            throw new JsonSerializationException("The tournament file " +
                "contains an invalid number of rounds.");
        }

        try
        {
            tournament.ValidateRoundCollection();
        }
        catch (InvalidOperationException e)
        {
            throw new JsonSerializationException(
                "The tournament file contains invalid round data.", e);
        }

        if (tournament.CurrentRound < 0
            || tournament.CurrentRound >= tournament.NumberOfRounds
            || tournament.Rounds is null
            || tournament.Rounds.Count != tournament.NumberOfRounds
            || tournament.Players is null
            || tournament.Players.Any(player => player is null)
            || tournament.ByePlayer is null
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

    private static void ValidateReferences(Tournament tournament)
    {
        HashSet<Player> knownPlayers = [.. tournament.Players, tournament.ByePlayer];
        HashSet<Player> tournamentPlayers = [.. tournament.Players];
        if (tournamentPlayers.Contains(tournament.ByePlayer)
            || tournamentPlayers.Count != tournament.Players.Count
            || tournament.ByePlayer.Group != Group.Bye
            || knownPlayers.Any(player => player.RoundsPlaying is null
                || player.RoundsPlaying.Any(roundNumber =>
                    roundNumber < 0 || roundNumber >= tournament.Rounds.Count)
                || player.Pairings.Keys.Any(roundNumber => roundNumber < 0 || roundNumber >= tournament.Rounds.Count)
                || player.Opponents.Keys.Any(roundNumber => roundNumber < 0 || roundNumber >= tournament.Rounds.Count)))
        {
            throw new JsonSerializationException("The tournament file contains invalid player or round references.");
        }

        for (int i = 0; i < tournament.Rounds.Count; i++)
        {
            Round round = tournament.Rounds[i];
            if (round.RoundIndex != i
                || round.Players.Any(player => !tournamentPlayers.Contains(player))
                || round.UnpairedPlayers.Any(player => !round.Players.Contains(player))
                || !round.Players.SetEquals(tournament.Players.Where(player => player.RoundsPlaying.Contains((sbyte)i))))
            {
                throw new JsonSerializationException("The tournament file contains invalid player or round references.");
            }

            HashSet<Player> pairedPlayers = [];
            foreach (Pairing pairing in round.Pairings)
            {
                bool whiteIsBye = pairing.White.Equals(tournament.ByePlayer);
                if (pairing.RoundNumber != i
                    || !round.Players.Contains(pairing.Black)
                    || (!whiteIsBye && !round.Players.Contains(pairing.White))
                    || pairing.Black.Group == Group.Bye
                    || (pairing.White.Group == Group.Bye && !whiteIsBye)
                    || pairing.Black.Equals(pairing.White)
                    || !pairedPlayers.Add(pairing.Black)
                    || (!whiteIsBye && !pairedPlayers.Add(pairing.White))
                    || !HasMatchingPlayerReferences(pairing.Black, pairing.White, pairing, i)
                    || !HasMatchingPlayerReferences(pairing.White, pairing.Black, pairing, i))
                {
                    throw new JsonSerializationException("The tournament file contains invalid pairing references.");
                }
            }

            if (pairedPlayers.Overlaps(round.UnpairedPlayers)
                || !pairedPlayers.Concat(round.UnpairedPlayers).ToHashSet().SetEquals(round.Players))
            {
                throw new JsonSerializationException("The tournament file contains invalid player or round references.");
            }

            HashSet<Pairing> roundPairings = [.. round.Pairings];
            foreach (Player player in tournament.Players.Append(tournament.ByePlayer))
            {
                if (player.Pairings.TryGetValue((sbyte)i, out Pairing? pairing)
                    && (pairing is null || !roundPairings.Contains(pairing) || !pairing.IsPlayerPaired(player)))
                {
                    throw new JsonSerializationException("The tournament file contains invalid pairing references.");
                }

                if (player.Opponents.TryGetValue((sbyte)i, out Player? opponent)
                    && (!knownPlayers.Contains(opponent)
                        || !player.Pairings.TryGetValue((sbyte)i, out pairing)
                        || !pairing.IsPlayerPaired(opponent)))
                {
                    throw new JsonSerializationException("The tournament file contains invalid opponent references.");
                }
            }
        }
    }

    private static bool HasMatchingPlayerReferences(Player player, Player opponent, Pairing pairing, int roundNumber) =>
        player.Pairings.TryGetValue((sbyte)roundNumber, out Pairing? storedPairing)
            && storedPairing is not null
            && storedPairing.Equals(pairing)
            && player.Opponents.TryGetValue((sbyte)roundNumber, out Player? storedOpponent)
            && storedOpponent is not null
            && storedOpponent.Equals(opponent);
}
