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
using GoCarlos.NET.Persistence;
using Newtonsoft.Json.Linq;

namespace GoCarlos.NET.Tests.Persistence;

public class TournamentStateSnapshotTests
{
    [Fact]
    public void Create_IncludesPersistedFieldsExceptNavigation()
    {
        Tournament tournament = CreateTournament();
        JObject file = JObject.Parse(TournamentPersistence.Serialize(tournament));
        JObject snapshot = JObject.Parse(TournamentStateSnapshot.Create(tournament).Json);

        AssertSameProperties(file, snapshot, nameof(Tournament.CurrentRound));
        AssertSameValues(file, snapshot, nameof(Tournament.CurrentRound), nameof(Tournament.TopGroupBar),
            nameof(Tournament.ByePlayer), nameof(Tournament.Players), nameof(Tournament.Rounds));
        AssertSameProperties((JObject)file[nameof(Tournament.CriteriaSettings)]!,
            (JObject)snapshot[nameof(Tournament.CriteriaSettings)]!);

        JObject filePlayer = file.DescendantsAndSelf().OfType<JObject>()
            .First(o => o[nameof(Player.Guid)]?.Value<string>() == tournament.Players[0].Guid.ToString()
                && o[nameof(Player.Data)] is not null);
        JObject snapshotPlayer = (JObject)snapshot[nameof(Tournament.Players)]![0]!;
        AssertSameProperties(filePlayer, snapshotPlayer);
        AssertSameValues(filePlayer, snapshotPlayer, nameof(Player.RoundsPlaying),
            nameof(Player.ColorBalancer), nameof(Player.PairingBalancer));
        AssertSameProperties((JObject)filePlayer[nameof(Player.Data)]!, (JObject)snapshotPlayer[nameof(Player.Data)]!);

        JObject fileRound = (JObject)file[nameof(Tournament.Rounds)]![0]!;
        JObject snapshotRound = (JObject)snapshot[nameof(Tournament.Rounds)]![0]!;
        AssertSameProperties(fileRound, snapshotRound);
        AssertSameValues(fileRound, snapshotRound, nameof(Round.Players), nameof(Round.UnpairedPlayers), nameof(Round.Pairings));
        AssertSameProperties((JObject)fileRound[nameof(Round.Pairings)]![0]!,
            (JObject)snapshotRound[nameof(Round.Pairings)]![0]!);
        AssertSameValues((JObject)fileRound[nameof(Round.Pairings)]![0]!,
            (JObject)snapshotRound[nameof(Round.Pairings)]![0]!, nameof(Pairing.Black), nameof(Pairing.White));
        Assert.Null(snapshot[nameof(Tournament.CurrentRound)]);
        Assert.Equal(file.ToString(), JObject.Parse(TournamentPersistence.Serialize(tournament)).ToString());
    }

    [Fact]
    public void Create_NavigationAndDerivedStandingsDoNotChangeSnapshot()
    {
        Tournament tournament = CreateTournament();
        TournamentStateSnapshot before = TournamentStateSnapshot.Create(tournament);
        Player player = tournament.Players[0];

        tournament.CurrentRound = 2;
        player.Points = 15;
        player.Score = 16;
        player.ScoreX = 17;
        player.SOS = 18;
        player.SODOS = 19;
        player.SOSOS = 20;
        player.Place = 21;
        player.SharedPlace = true;

        TournamentStateSnapshot after = TournamentStateSnapshot.Create(tournament);
        Assert.Equal(before, after);
        Assert.Equal(before.GetHashCode(), after.GetHashCode());
    }

    [Fact]
    public void Create_AutomaticTopBarIsDerivedButManualTopBarIsCompared()
    {
        Tournament tournament = CreateTournament();
        TournamentStateSnapshot automatic = TournamentStateSnapshot.Create(tournament);
        tournament.TopGroupBar = 999m;
        Assert.Equal(automatic, TournamentStateSnapshot.Create(tournament));

        tournament.AutomaticTopGroupBar = false;
        TournamentStateSnapshot manual = TournamentStateSnapshot.Create(tournament);
        Assert.NotEqual(automatic, manual);
        tournament.TopGroupBar = 998m;
        Assert.NotEqual(manual, TournamentStateSnapshot.Create(tournament));
    }

    [Fact]
    public void Create_CollectionInsertionOrderDoesNotChangeSetsOrDictionaries()
    {
        Tournament tournament = CreateTournament();
        Player player = tournament.Players[0];
        player.ColorBalancer[1] = 1;
        player.PairingBalancer[1] = -1;
        TournamentStateSnapshot before = TournamentStateSnapshot.Create(tournament);

        ReinsertInReverse(player.RoundsPlaying);
        ReinsertInReverse(tournament.Rounds[0].Players);
        ReinsertInReverse(tournament.Rounds[2].UnpairedPlayers);
        ReinsertInReverse(player.ColorBalancer);
        ReinsertInReverse(player.PairingBalancer);

        Assert.Equal(before, TournamentStateSnapshot.Create(tournament));
    }

    [Fact]
    public void Create_OrderedListsRemainOrdered()
    {
        Tournament tournament = CreateTournament();
        TournamentStateSnapshot before = TournamentStateSnapshot.Create(tournament);

        tournament.Players.Reverse();
        Assert.NotEqual(before, TournamentStateSnapshot.Create(tournament));
        tournament.Players.Reverse();
        Assert.Equal(before, TournamentStateSnapshot.Create(tournament));

        tournament.Rounds[0].Pairings.Reverse();
        Assert.NotEqual(before, TournamentStateSnapshot.Create(tournament));
        tournament.Rounds[0].Pairings.Reverse();
        tournament.CriteriaSettings.Criterias.Move(0, 1);
        Assert.NotEqual(before, TournamentStateSnapshot.Create(tournament));
    }

    [Fact]
    public void Create_SnapshotIsDetachedAndTracksMeaningfulEditsAndReverts()
    {
        Tournament tournament = CreateTournament();
        TournamentStateSnapshot before = TournamentStateSnapshot.Create(tournament);
        Pairing pairing = tournament.Rounds[0].Pairings[0];
        Player player = tournament.Players[0];

        tournament.CountCurrentRound = true;
        Assert.NotEqual(before, TournamentStateSnapshot.Create(tournament));
        tournament.CountCurrentRound = false;

        player.Data.Club = "Changed club";
        Assert.NotEqual(before, TournamentStateSnapshot.Create(tournament));
        player.Data.Club = "";

        Result originalResult = pairing.Result;
        pairing.Result = Result.DRAW;
        Assert.NotEqual(before, TournamentStateSnapshot.Create(tournament));
        pairing.Result = originalResult;

        (pairing.Black, pairing.White) = (pairing.White, pairing.Black);
        Assert.NotEqual(before, TournamentStateSnapshot.Create(tournament));
        (pairing.Black, pairing.White) = (pairing.White, pairing.Black);

        tournament.Rounds[2].RemovePlayer(player);
        Assert.NotEqual(before, TournamentStateSnapshot.Create(tournament));
        tournament.Rounds[2].AddPlayer(player);

        Assert.Equal(before, TournamentStateSnapshot.Create(tournament));
    }

    [Fact]
    public void Create_PersistenceRoundTripPreservesSnapshot()
    {
        Tournament tournament = CreateTournament();
        TournamentStateSnapshot before = TournamentStateSnapshot.Create(tournament);

        Tournament loaded = TournamentPersistence.Deserialize(TournamentPersistence.Serialize(tournament));

        TournamentStateSnapshot after = TournamentStateSnapshot.Create(loaded);
        Assert.Equal(before.Json, after.Json);
        Assert.Equal(before, after);
    }

    private static Tournament CreateTournament()
    {
        Tournament tournament = new(3);
        tournament.ByePlayer.Grade = "30k";
        for (int i = 0; i < 4; i++)
        {
            Player player = new() { Grade = "30k", StartScore = 10 + i };
            player.Data.Name = $"Player {i}";
            tournament.Players.Add(player);
            foreach (Round round in tournament.Rounds)
                round.AddPlayer(player);
        }

        Assert.NotNull(tournament.Rounds[0].AddPairing(tournament.Players[0], tournament.Players[1], 0, false, false));
        Assert.NotNull(tournament.Rounds[0].AddPairing(tournament.Players[2], tournament.Players[3], 0, false, false));
        Assert.NotNull(tournament.Rounds[1].AddPairing(tournament.Players[2], tournament.ByePlayer, 0, false, false));
        return tournament;
    }

    private static void AssertSameProperties(JObject expected, JObject actual, params string[] excluded)
    {
        string[] ignored = ["$id", .. excluded];
        Assert.Equal(expected.Properties().Select(p => p.Name).Except(ignored, StringComparer.Ordinal)
                .OrderBy(n => n, StringComparer.Ordinal),
            actual.Properties().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal));
    }

    private static void AssertSameValues(JObject expected, JObject actual, params string[] excluded)
    {
        foreach (JProperty property in expected.Properties())
        {
            if (property.Name == "$id" || excluded.Contains(property.Name, StringComparer.Ordinal))
                continue;

            Assert.True(JToken.DeepEquals(property.Value, actual[property.Name]),
                $"Persisted property {property.Name} differs from its snapshot representation.");
        }
    }

    private static void ReinsertInReverse<T>(HashSet<T> set)
    {
        T[] items = [.. set.Reverse()];
        set.Clear();
        foreach (T item in items)
            set.Add(item);
    }

    private static void ReinsertInReverse<TKey, TValue>(Dictionary<TKey, TValue> dictionary) where TKey : notnull
    {
        KeyValuePair<TKey, TValue>[] items = [.. dictionary.Reverse()];
        dictionary.Clear();
        foreach (var item in items)
            dictionary.Add(item.Key, item.Value);
    }
}




