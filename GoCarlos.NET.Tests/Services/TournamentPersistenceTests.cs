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
using GoCarlos.NET.Models.Egd;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Models.Records;
using GoCarlos.NET.Persistence;
using GoCarlos.NET.Services.Impl;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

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

    [Fact]
    public void SerializeAndDeserialize_AppliedSettingsPreserveRoundsCriteriaAndResult()
    {
        Tournament original = CreateTournament();
        Assert.Single(original.Rounds[1].Pairings).Result = Result.DRAW;
        Criteria duplicate = CriteriaSettings.AllCriteriaDict[CriteriaType.SOS];
        TournamentSettings settings = TournamentSettings.FromTournament(original) with
        {
            Name = "Applied cup",
            NumberOfRounds = 3,
            HandicapReduction = 4,
            AutomaticTopGroupBar = false,
            TopGroupBar = 28m,
            BottomGroupBar = 1m,
            SuperGroupGap = 3m,
            C1 = duplicate,
            C2 = duplicate
        };
        original.ApplySettings(settings);

        Tournament restored = TournamentPersistence.Deserialize(TournamentPersistence.Serialize(original));

        Assert.Equal(settings, TournamentSettings.FromTournament(restored));
        Assert.Equal(3, restored.Rounds.Count);
        Assert.Equal(1, restored.CurrentRound);
        Assert.Equal(Result.DRAW, Assert.Single(restored.Rounds[1].Pairings).Result);
        Assert.Empty(restored.Rounds[2].Pairings);
        Assert.All(restored.Players, p => Assert.Contains(p, restored.Rounds[2].Players));
        AssertSamePlayerPairings(original, restored);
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
    public void SerializeToUtf8_MatchesSerialize_WithoutBom()
    {
        Tournament tournament = CreateTournament();
        tournament.Name = "Turnaj Dovčík – Žilina";

        ReadOnlyMemory<byte> utf8 = TournamentPersistence.SerializeToUtf8(tournament);

        Assert.Equal(new System.Text.UTF8Encoding(false).GetBytes(TournamentPersistence.Serialize(tournament)), utf8.ToArray());
    }

    [Fact]
    public void Serialize_WritesIdsOnlyForPlayersAndPairings()
    {
        Tournament tournament = CreateTournament();

        JObject json = JObject.Parse(TournamentPersistence.Serialize(tournament));
        List<JObject> withId = [.. json.DescendantsAndSelf().OfType<JObject>().Where(o => o["$id"] is not null)];

        // Two players, the bye player and the single pairing.
        Assert.Equal(4, withId.Count);
        Assert.All(withId, o => Assert.NotNull(o["Guid"]));
        Assert.Null(json["$id"]);
        Assert.Null(json["CriteriaSettings"]!["$id"]);
        Assert.All(json["Rounds"]!.Children<JObject>(), round => Assert.Null(round["$id"]));
    }

    [Fact]
    public void CreateSnapshot_MutatingOriginalDoesNotChangeSnapshot()
    {
        Tournament original = CreateTournament();

        TournamentJsonSnapshot snapshot = TournamentPersistence.CreateSnapshot(original);
        original.Name = "Changed after snapshot";
        original.Players.Clear();

        Tournament restored = TournamentPersistence.Deserialize(snapshot.Json);
        Assert.Equal("Cup", restored.Name);
        Assert.Equal(2, restored.Players.Count);
    }

    [Fact]
    public void CreateSnapshot_InvalidTournament_ThrowsInsteadOfProducingUnloadableJson()
    {
        Tournament invalidTournament = CreateTournament();
        invalidTournament.Rounds[0].Players.Add(CreatePlayer("Unknown"));

        Assert.Throws<JsonSerializationException>(() => TournamentPersistence.CreateSnapshot(invalidTournament));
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
        Assert.Equal(originalCriteria, tournament.CriteriaSettings.Criterias.Select(c => c.Type));
    }

    [Fact]
    public async Task SerializeSnapshot_MutationWhileSerializationBlocked_PreservedPreSaveJson()
    {
        Tournament original = CreateTournament();
        original.Name = "Pre-save name";

        TournamentJsonSnapshot snapshot = TournamentPersistence.CreateSnapshot(original);

        TaskCompletionSource serializationStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource serializationRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Task<string> serialization = Task.Run(async () =>
        {
            serializationStarted.SetResult();
            await serializationRelease.Task;
            return snapshot.Json;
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
            TournamentJsonSnapshot snapshot = TournamentPersistence.CreateSnapshot(original);
            original.Name = "ThreadPool";
            return snapshot.Json;
        });

        JObject persistedTournament = JObject.Parse(json);
        Assert.Equal("Cup", (string?)persistedTournament["Name"]);
        Assert.Equal("ThreadPool", original.Name);
    }

    private static readonly string[] DerivedPlayerProperties =
        ["Points", "Score", "ScoreX", "SOS", "SOSOS", "SODOS", "Place", "SharedPlace"];

    [Fact]
    public void Serialize_OmitsDerivedPlayerCriteria()
    {
        Tournament tournament = CreateTournament();
        new CriteriaCalculator().Calculate(tournament, tournament.CriteriaRound);

        List<JObject> players = FullPlayerObjects(JObject.Parse(TournamentPersistence.Serialize(tournament)));

        Assert.Equal(3, players.Count); // two players and the bye player
        Assert.All(players, player =>
        {
            Assert.NotNull(player["StartScore"]);
            Assert.All(DerivedPlayerProperties, name => Assert.Null(player[name]));
        });
    }

    // Players are written in full only at their first occurrence; later ones are "$ref" objects.
    private static List<JObject> FullPlayerObjects(JObject json) =>
        [.. json.DescendantsAndSelf().OfType<JObject>().Where(o => o["Guid"] is not null && o["RoundsPlaying"] is not null)];

    [Fact]
    public void Serialize_OmitsOpponentsAndPairingsOfPlayers()
    {
        List<JObject> players = FullPlayerObjects(JObject.Parse(TournamentPersistence.Serialize(CreateTournament())));

        Assert.Equal(3, players.Count);
        Assert.All(players, player =>
        {
            Assert.Null(player["Opponents"]);
            Assert.Null(player["Pairings"]);
        });
    }

    [Fact]
    public void SerializeAndDeserialize_LargeTournament_LoadsWithLowNestingDepth()
    {
        Tournament original = CreateLargeTournament(playerCount: 301, numberOfRounds: 10);

        string json = TournamentPersistence.Serialize(original);
        Tournament restored = TournamentPersistence.Deserialize(json);

        Assert.True(MaxDepth(json) <= 16, $"Nesting depth {MaxDepth(json)} should not grow with the number of players.");
        Assert.Equal(301, restored.Players.Count);
        Assert.All(restored.Rounds, round => Assert.Equal(151, round.Pairings.Count));
        AssertSamePlayerPairings(original, restored);
    }

    [Fact]
    public void Serialize_NestingDepthDoesNotDependOnPlayerCount()
    {
        int small = MaxDepth(TournamentPersistence.Serialize(CreateLargeTournament(playerCount: 5, numberOfRounds: 10)));
        int large = MaxDepth(TournamentPersistence.Serialize(CreateLargeTournament(playerCount: 301, numberOfRounds: 10)));

        Assert.Equal(small, large);
    }

    [Fact]
    public void Deserialize_NestingDeeperThanLimit_ThrowsInsteadOfOverflowingTheStack()
    {
        // Far deeper than any saved tournament; must fail as a catchable JsonException.
        string json = "{\"Name\":\"Deep\",\"Unknown\":" + new string('[', 5000) + new string(']', 5000) + "}";

        Assert.ThrowsAny<JsonException>(() => TournamentPersistence.Deserialize(json));
    }

    [Fact]
    public void Deserialize_NullRounds_ThrowsJsonSerializationException()
    {
        JObject json = JObject.Parse(TournamentPersistence.Serialize(CreateTournament()));
        // Players are first written in full inside "Rounds"; move them to "Players" so that dropping
        // the rounds leaves no unresolved "$ref" and only the missing rounds are wrong.
        JToken bye = json["ByePlayer"]!;
        json["Players"] = new JArray(FullPlayerObjects(json)
            .Where(player => !JToken.DeepEquals(player, bye))
            .Select(player => player.DeepClone()));
        json["Rounds"] = JValue.CreateNull();

        JsonSerializationException e = Assert.Throws<JsonSerializationException>(() =>
            TournamentPersistence.Deserialize(json.ToString()));
        Assert.Contains("round data", e.Message);
    }

    [Fact]
    public void Deserialize_NumberOfRoundsDoesNotMatchRounds_ThrowsInsteadOfDroppingRounds()
    {
        JObject json = JObject.Parse(TournamentPersistence.Serialize(CreateTournament()));
        json["NumberOfRounds"] = 1;
        json["CurrentRound"] = 0;

        JsonSerializationException e = Assert.Throws<JsonSerializationException>(() =>
            TournamentPersistence.Deserialize(json.ToString()));
        Assert.Contains("round data", e.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void Deserialize_NumberOfRoundsOutOfRange_ThrowsJsonSerializationException(int numberOfRounds)
    {
        JObject json = JObject.Parse(TournamentPersistence.Serialize(CreateTournament()));
        json["NumberOfRounds"] = numberOfRounds;

        Assert.Throws<JsonSerializationException>(() => TournamentPersistence.Deserialize(json.ToString()));
    }

    [Fact]
    public void Deserialize_DoesNotRunNumberOfRoundsSetter()
    {
        Tournament original = CreateTournament();

        Tournament restored = TournamentPersistence.Deserialize(TournamentPersistence.Serialize(original));

        Assert.Equal(2, restored.NumberOfRounds);
        Assert.Equal(2, restored.Rounds.Count);
        Assert.Single(restored.Rounds[1].Pairings);
        // The public setter still adds and removes rounds after loading.
        restored.NumberOfRounds = 3;
        Assert.Equal(3, restored.Rounds.Count);
    }

    [Fact]
    public void Deserialize_PlayerPairedTwiceInOneRound_ThrowsJsonSerializationException()
    {
        Tournament tournament = CreateLargeTournament(playerCount: 4, numberOfRounds: 1);
        Round round = tournament.Rounds[0];
        // Bypasses Round.AddPairing: the first pairing's black player is paired a second time.
        round.Pairings.Add(new Pairing(round.Pairings[0].Black, round.Pairings[1].White, 0, "", 0));

        Assert.Throws<JsonSerializationException>(() =>
            TournamentPersistence.Deserialize(TournamentPersistence.Serialize(tournament)));
    }

    private static void AssertSamePlayerPairings(Tournament expected, Tournament actual)
    {
        Dictionary<Guid, Player> actualPlayers = actual.Players.Append(actual.ByePlayer).ToDictionary(p => p.Guid);

        foreach (Player expectedPlayer in expected.Players.Append(expected.ByePlayer))
        {
            Player actualPlayer = actualPlayers[expectedPlayer.Guid];

            Assert.Equal(
                expectedPlayer.Opponents.OrderBy(kv => kv.Key).Select(kv => (kv.Key, kv.Value.Guid)),
                actualPlayer.Opponents.OrderBy(kv => kv.Key).Select(kv => (kv.Key, kv.Value.Guid)));
            Assert.Equal(
                expectedPlayer.Pairings.OrderBy(kv => kv.Key).Select(kv => (kv.Key, kv.Value.Guid)),
                actualPlayer.Pairings.OrderBy(kv => kv.Key).Select(kv => (kv.Key, kv.Value.Guid)));

            // The rebuilt dictionaries point at the very objects of the loaded rounds.
            foreach ((sbyte round, Pairing pairing) in actualPlayer.Pairings)
            {
                Assert.Contains(actual.Rounds[round].Pairings, p => ReferenceEquals(p, pairing));
                Assert.Same(pairing.Black == actualPlayer ? pairing.White : pairing.Black, actualPlayer.Opponents[round]);
            }
        }
    }

    private static int MaxDepth(string json)
    {
        using JsonTextReader reader = new(new StringReader(json));
        int max = 0;
        while (reader.Read())
            max = Math.Max(max, reader.Depth);
        return max;
    }

    // Every player plays every round; an odd player count gives one player a bye per round.
    private static Tournament CreateLargeTournament(int playerCount, sbyte numberOfRounds)
    {
        Tournament tournament = new(numberOfRounds) { Name = "Large", CurrentRound = (sbyte)(numberOfRounds - 1) };
        for (int i = 0; i < playerCount; i++)
        {
            Player player = new(new EGD_Data
            {
                Name = $"P{i}",
                Last_Name = "Player",
                Grade = "1d",
                Gor = "2100",
            }, numberOfRounds);
            tournament.Players.Add(player);
            tournament.UpdatePlayerPlayingRounds(player);
        }

        Random random = new(12345);
        foreach (Round round in tournament.Rounds)
        {
            List<Player> order = [.. tournament.Players.OrderBy(_ => random.Next())];
            for (int k = 0; k + 1 < order.Count; k += 2)
                Assert.NotNull(round.AddPairing(order[k], order[k + 1], 0, true, false));
            if (order.Count % 2 == 1)
                Assert.NotNull(round.AddPairing(order[^1], tournament.ByePlayer, 0, true, false));
        }

        return tournament;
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
