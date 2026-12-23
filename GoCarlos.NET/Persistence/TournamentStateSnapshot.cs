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
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace GoCarlos.NET.Persistence;

internal class TournamentStateSnapshot : IEquatable<TournamentStateSnapshot>
{
    private static readonly IContractResolver ContractResolver = new SnapshotContractResolver();
    private readonly JObject _content;

    private TournamentStateSnapshot(JObject content) => _content = content;

    public static TournamentStateSnapshot Create(Tournament tournament)
    {
        ArgumentNullException.ThrowIfNull(tournament);

        JsonSerializer serializer = JsonSerializer.Create(new JsonSerializerSettings
        {
            ContractResolver = ContractResolver,
            Culture = CultureInfo.InvariantCulture
        });

        JObject content = JObject.FromObject(tournament, serializer);
        if (tournament.AutomaticTopGroupBar)
        {
            content[nameof(Tournament.TopGroupBar)] = AutomaticTopGroupBar.Calculate(
                tournament.BottomGroupBar, tournament.Players);
        }

        content[nameof(Tournament.ByePlayer)] = ProjectPlayer(tournament.ByePlayer, serializer);
        content[nameof(Tournament.Players)] = new JArray(tournament.Players.Select(p => ProjectPlayer(p, serializer)));
        content[nameof(Tournament.Rounds)] = new JArray(tournament.Rounds.Select(r => ProjectRound(r, serializer)));
        return new TournamentStateSnapshot(content);
    }

    private static JObject ProjectPlayer(Player player, JsonSerializer serializer)
    {
        JObject result = JObject.FromObject(player, serializer);
        result[nameof(Player.RoundsPlaying)] = new JArray(player.RoundsPlaying.OrderBy(r => r));
        result[nameof(Player.ColorBalancer)] = ProjectBalancer(player.ColorBalancer);
        result[nameof(Player.PairingBalancer)] = ProjectBalancer(player.PairingBalancer);
        return result;
    }

    private static JObject ProjectBalancer(Dictionary<sbyte, sbyte> balancer)
    {
        JObject result = [];
        foreach (var entry in balancer.OrderBy(e => e.Key))
            result[entry.Key.ToString(CultureInfo.InvariantCulture)] = entry.Value;
        return result;
    }

    private static JObject ProjectRound(Round round, JsonSerializer serializer)
    {
        JObject result = JObject.FromObject(round, serializer);
        result[nameof(Round.Players)] = PlayerIds(round.Players);
        result[nameof(Round.UnpairedPlayers)] = PlayerIds(round.UnpairedPlayers);
        result[nameof(Round.Pairings)] = new JArray(round.Pairings.Select(p => ProjectPairing(p, serializer)));
        return result;
    }

    private static JArray PlayerIds(IEnumerable<Player> players)
        => [.. players.Select(p => p.Guid).OrderBy(id => id)];

    private static JObject ProjectPairing(Pairing pairing, JsonSerializer serializer)
    {
        JObject result = JObject.FromObject(pairing, serializer);
        result[nameof(Pairing.Black)] = pairing.Black.Guid;
        result[nameof(Pairing.White)] = pairing.White.Guid;
        return result;
    }

    public bool Equals(TournamentStateSnapshot? other)
        => other is not null && JToken.DeepEquals(_content, other._content);

    public override bool Equals(object? obj) => obj is TournamentStateSnapshot other && Equals(other);

    public override int GetHashCode() => JToken.EqualityComparer.GetHashCode(_content);

    internal string Json => _content.ToString(Formatting.None);

    private sealed class SnapshotContractResolver : DefaultContractResolver
    {
        protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
        {
            JsonProperty property = base.CreateProperty(member, memberSerialization);
            Type? type = member.DeclaringType;
            string? name = property.PropertyName;

            if ((type == typeof(Tournament) && name is nameof(Tournament.CurrentRound)
                    or nameof(Tournament.Rounds) or nameof(Tournament.Players) or nameof(Tournament.ByePlayer))
                || (type == typeof(Player) && name is nameof(Player.RoundsPlaying)
                    or nameof(Player.ColorBalancer) or nameof(Player.PairingBalancer))
                || (type == typeof(Round) && name is nameof(Round.Players)
                    or nameof(Round.UnpairedPlayers) or nameof(Round.Pairings))
                || (type == typeof(Pairing) && name is nameof(Pairing.Black) or nameof(Pairing.White)))
            {
                property.Ignored = true;
            }
            return property;
        }
    }
}
