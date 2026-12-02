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
using GoCarlos.NET.Services.Impl;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GoCarlos.NET.Tests.Persistence;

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
    public void Deserialize_RoundNumberDoesNotMatchItsPosition_ThrowsJsonSerializationException()
    {
        JObject tournamentJson = JObject.Parse(TournamentPersistence.Serialize(CreateTournament()));
        tournamentJson["Rounds"]![0]!["RoundNumber"] = 1;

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
