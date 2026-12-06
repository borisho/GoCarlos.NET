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
using GoCarlos.NET.Services.Impl;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Windows.Xps.Serialization;

namespace GoCarlos.NET.Tests.Services;

public class TournamentPersistenceTests
{
    [Fact]
    public void SerializeAndDeserialize_PreservesTournamentState()
    {
        string[] collection = ["Alice", "Bob"];
        Tournament original = CreateTournament();

        string json = TournamentPersistence.Serialize(original);
        Tournament restored = TournamentPersistence.Deserialize(json);

        Assert.Equal("Cup", restored.Name);
        Assert.Equal(1, restored.CurrentRound);
        Assert.Equal(2, restored.NumberOfRounds);
        Assert.Equal(2, restored.Players.Count);
        Pairing pairing = Assert.Single(restored.Rounds[1].Pairings);
        Assert.Contains(pairing.Black.Data.Name, collection);
        Assert.Contains(pairing.White.Data.Name, collection);
        Assert.NotEqual(pairing.Black.Data.Name, pairing.White.Data.Name);
        Assert.Equal(5, restored.CriteriaSettings.Criterias.Count);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    public void Deserialize_MalformedOrEmptyTournament_ThrowsJsonSerializationException(string json)
    {
        Assert.Throws<JsonSerializationException>(() => TournamentPersistence.Deserialize(json));
    }

    [Fact]
    public void Deserialize_OutOfRangeCurrentRound_ThrowsJsonSerializationException()
    {
        const string json = "{\"NumberOfRounds\":2,\"CurrentRound\":2}";

        Assert.Throws<JsonSerializationException>(() => TournamentPersistence.Deserialize(json));
    }

    [Fact]
    public void Deserialize_RoundIndexDoesNotMatchItsPosition_ThrowsJsonSerializationException()
    {
        JObject tournamentJson = JObject.Parse(TournamentPersistence.Serialize(CreateTournament()));
        tournamentJson["Rounds"]![0]!["RoundIndex"] = 1;

        Assert.Throws<JsonSerializationException>(() =>
            TournamentPersistence.Deserialize(tournamentJson.ToString()));
    }

    [Fact]
    public void Deserialize_RoundContainsPlayerOutsideTournament_ThrowsJsonSerializationException()
    {
        Tournament invalidTournament = CreateTournament();
        invalidTournament.Rounds[0].Players.Add(CreatePlayer("Unknown"));

        Assert.Throws<JsonSerializationException>(() =>
            TournamentPersistence.Deserialize(TournamentPersistence.Serialize(invalidTournament)));
    }

    [Fact]
    public void Deserialize_PlayerHasOutOfRangePlayingRound_ThrowsJsonSerializationException()
    {
        Tournament invalidTournament = CreateTournament();
        invalidTournament.Players[0].RoundsPlaying.Add(2);

        Assert.Throws<JsonSerializationException>(() =>
            TournamentPersistence.Deserialize(TournamentPersistence.Serialize(invalidTournament)));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void Deserialize_InvalidCriteriaCount_ThrowsJsonSerializationException(int count)
    {
        JObject tournamentJson = JObject.Parse(TournamentPersistence.Serialize(new Tournament(2)));
        JArray criteriaJson = (JArray)tournamentJson["CriteriaSettings"]!["Criterias"]!;

        while (criteriaJson.Count > count)
        {
            criteriaJson.RemoveAt(criteriaJson.Count - 1);
        }

        while (criteriaJson.Count < count)
        {
            criteriaJson.Add(criteriaJson[criteriaJson.Count - 1].DeepClone());
        }

        Assert.Throws<JsonSerializationException>(() =>
            TournamentPersistence.Deserialize(tournamentJson.ToString()));
    }

    [Fact]
    public void CreateSnapshot_MutatingOriginalDoesNotChangeSnapshot()
    {
        Tournament original = CreateTournament();

        TournamentSnapshot snapshot = TournamentPersistence.CreateSnapshot(original);
        original.Name = "Changed after snapshot";
        original.Players.Clear();

        Assert.Equal("Cup", snapshot.Tournament.Name);
        Assert.Equal(2, snapshot.Tournament.Players.Count);
        Assert.NotSame(original, snapshot.Tournament);
    }

    [Fact]
    public void Serialize_DoesNotMutateState()
    {
        Tournament tournament = CreateTournament();
        int originalPlayerCount = tournament.Players.Count;
        sbyte originalCurrentRound = tournament.CurrentRound;
        decimal originalScore = tournament.Players[0].Score;
        CriteriaType[] originalCriteria = [.. tournament.CriteriaSettings.Criterias.Select(c => c.Type)];

        string json = TournamentPersistence.Serialize(tournament);

        Assert.False(string.IsNullOrWhiteSpace(json));
        Assert.Equal("Cup", tournament.Name);
        Assert.Equal(originalPlayerCount, tournament.Players.Count);
        Assert.Equal(originalCurrentRound, tournament.CurrentRound);
        Assert.Equal(originalScore, tournament.Players[0].Score);
        Assert.Equal(originalCriteria, tournament.CriteriaSettings.Criterias.Select(c =>c.Type));
    }

    [Fact]
    public async Task SerializeSnapshot_MutationWhileSerializationBlocked_PreservedPreSaveJson()
    {
        Tournament original = CreateTournament();
        original.Name = "Pre-save name";

        TournamentSnapshot snapshot = TournamentPersistence.CreateSnapshot(original);

        TaskCompletionSource serializationStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource serializationRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Task<string> serialization = Task.Run(async () =>
        {
            serializationStarted.SetResult();
            await serializationRelease.Task;
            return TournamentPersistence.Serialize(snapshot.Tournament);
        });

        await serializationStarted.Task;
        original.Name = "Post-save name";
        original.Players.Clear();
        original.Players.Add(CreatePlayer("PostSave"));

        serializationRelease.SetResult();
        string persistedJson = await serialization;

        JObject persistedTournament = JObject.Parse(persistedJson);
        Assert.Equal("Pre-save name", (string?)persistedTournament["Name"]);

        JArray persistedPlayers = Assert.IsType<JArray>(persistedTournament["Players"]);
        Assert.Equal(2, persistedPlayers.Count);
        Assert.DoesNotContain(persistedPlayers, player => (string?)player["Data"]?["Name"] == "PostSave");
    }

    [Fact]
    public async Task CreateSnapshotAndSerialize_FromThreadPool_DoesNotRequieWpf()
    {
        Tournament original = CreateTournament();

        string json = await Task.Run(() =>
        {
            TournamentSnapshot snapshot = TournamentPersistence.CreateSnapshot(original);
            original.Name = "ThreadPool";
            return TournamentPersistence.Serialize(snapshot.Tournament);
        });

        JObject persistedTournament = JObject.Parse(json);
        Assert.Equal("Cup", (string?)persistedTournament["Name"]);
        Assert.Equal("ThreadPool", original.Name);
    }

    private static Tournament CreateTournament()
    {
        Tournament tournament = new(2)
        {
            Name = "Cup",
            CurrentRound = 1,
        };
        Player black = CreatePlayer("Alice");
        Player white = CreatePlayer("Bob");
        tournament.Players.Add(black);
        tournament.Players.Add(white);

        foreach (Round round in tournament.Rounds)
        {
            round.AddPlayer(black);
            round.AddPlayer(white);
        }

        tournament.Rounds[1].AddPairing(black, white, 0, true, false);
        return tournament;
    }

    private static Player CreatePlayer(string name) => new(new EGD_Data
    {
        Name = name,
        Last_Name = "Player",
        Grade = "1d",
        Gor = "2100",
    }, 2);
}
