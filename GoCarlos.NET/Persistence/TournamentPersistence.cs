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

/// <summary>
/// Serializes, deserializes, and validates tournament data stored as JSON.
/// </summary>
public static class TournamentPersistence
{
    /// <summary>
    /// Creates a validated UTF-8 JSON snapshot of a tournament.
    /// </summary>
    /// <param name="tournament">The tournament to validate and serialize.</param>
    /// <returns>A snapshot containing UTF-8 JSON without a byte-order mark.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tournament"/> is <see langword="null"/>.</exception>
    /// <exception cref="JsonSerializationException">The tournament contains invalid structure or references.</exception>
    public static TournamentJsonSnapshot CreateSnapshot(Tournament tournament)
    {
        ArgumentNullException.ThrowIfNull(tournament);
        Validate(tournament);
        ReadOnlyMemory<byte> utf8Json = SerializeToUtf8(tournament);
        TournamentStateSnapshot stateSnapshot = TournamentStateSnapshot.Create(tournament);
        return new TournamentJsonSnapshot(utf8Json) { StateSnapshot = stateSnapshot };
    }

    /// <summary>
    /// Serializes a tournament to a JSON string using the application's shared JSON settings.
    /// </summary>
    /// <param name="tournament">The tournament to serialize.</param>
    /// <returns>The compact JSON representation of the tournament.</returns>
    public static string Serialize(Tournament tournament)
        => JsonConvert.SerializeObject(tournament, Utils.JsonSerializerSettings);

    /// <summary>
    /// Serializes a tournament directly to UTF-8 bytes without a byte-order mark.
    /// </summary>
    /// <param name="tournament">The tournament to serialize.</param>
    /// <returns>The serialized JSON bytes.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tournament"/> is <see langword="null"/>.</exception>
    public static ReadOnlyMemory<byte> SerializeToUtf8(Tournament tournament)
    {
        ArgumentNullException.ThrowIfNull(tournament);

        MemoryStream buffer = new();
        using (StreamWriter writer = new(
            buffer,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            bufferSize: 16 * 1024,
            leaveOpen: true))
        using (JsonTextWriter jsonWriter = new(writer) { CloseOutput = false })
        {
            JsonSerializer.Create(Utils.JsonSerializerSettings).Serialize(jsonWriter, tournament);
        }

        return buffer.GetBuffer().AsMemory(0, (int)buffer.Length);
    }

    /// <summary>
    /// Deserializes a tournament from a JSON string.
    /// </summary>
    /// <param name="json">The JSON text containing the tournament.</param>
    /// <returns>The deserialized and validated tournament.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is <see langword="null"/>.</exception>
    public static Tournament Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using StringReader reader = new(json);

        return Deserialize(reader);
    }

    /// <summary>
    /// Deserializes a tournament directly from a text reader, rebuilding derived player indexes
    /// and validating the complete object graph.
    /// </summary>
    /// <param name="reader">The reader providing the tournament JSON.</param>
    /// <returns>The deserialized and validated tournament.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="reader"/> is <see langword="null"/>.</exception>
    /// <exception cref="JsonSerializationException">The JSON is empty or contains invalid tournament data.</exception>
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

    /// <summary>
    /// Validates a tournament before serialization or after deserialization.
    /// </summary>
    /// <param name="tournament">The tournament to validate.</param>
    private static void Validate(Tournament tournament)
    {
        ValidateStructure(tournament);
        ValidateReferences(tournament);
    }

    /// <summary>
    /// Rebuilds each player's opponent and pairing indexes from the rounds' pairing collections.
    /// </summary>
    /// <param name="tournament">The structurally valid tournament to index.</param>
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

    /// <summary>
    /// Validates tournament and round collections for missing, null, or out-of-range values.
    /// </summary>
    /// <param name="tournament">The tournament whose structure will be checked.</param>
    /// <exception cref="JsonSerializationException">The tournament structure is invalid.</exception>
    private static void ValidateStructure(Tournament tournament)
    {
        if (tournament.NumberOfRounds is < 1 or > 10)
        {
            throw new JsonSerializationException(
                "The tournament file contains an invalid number of rounds.");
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

    /// <summary>
    /// Validates that players, rounds, pairings, opponents, and unpaired-player collections refer
    /// consistently to the same object graph.
    /// </summary>
    /// <param name="tournament">The structurally valid tournament to validate.</param>
    /// <exception cref="JsonSerializationException">One or more references are inconsistent or invalid.</exception>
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

    /// <summary>
    /// Checks whether a player indexes the expected pairing and opponent for a round.
    /// </summary>
    /// <param name="player">The player whose indexes are checked.</param>
    /// <param name="opponent">The expected opponent.</param>
    /// <param name="pairing">The expected pairing.</param>
    /// <param name="roundNumber">The zero-based round index.</param>
    /// <returns><see langword="true"/> when both stored references match; otherwise <see langword="false"/>.</returns>
    private static bool HasMatchingPlayerReferences(Player player, Player opponent, Pairing pairing, int roundNumber) =>
        player.Pairings.TryGetValue((sbyte)roundNumber, out Pairing? storedPairing)
            && storedPairing is not null
            && storedPairing.Equals(pairing)
            && player.Opponents.TryGetValue((sbyte)roundNumber, out Player? storedOpponent)
            && storedOpponent is not null
            && storedOpponent.Equals(opponent);
}
