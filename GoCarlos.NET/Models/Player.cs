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

using GoCarlos.NET.Models.Egd;
using GoCarlos.NET.Models.Enums;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;

namespace GoCarlos.NET.Models;

public sealed class Player() : IEquatable<Player?>
{
    public Player(EGD_Data data, sbyte numberOfRounds) : this(data)
    {
        for (sbyte roundNumber = 0; roundNumber < numberOfRounds; roundNumber++)
        {
            RoundsPlaying.Add(roundNumber);
        }
    }

    public Player(EGD_Data data, HashSet<sbyte> roundsPlaying) : this(data)
    {
        RoundsPlaying = roundsPlaying;
    }

    private Player(EGD_Data data) : this()
    {
        Data = data;
        Grade = Data.Grade;
        Rating = int.TryParse(data.Gor, out int parsedRating)
            ? parsedRating
            : Utils.GetRating(Grade);
        StartScore = Utils.GetValue(Grade);
        Score = StartScore;
    }

    public EGD_Data Data { get; set; } = new();

    public Group Group { get; set; } = Group.Default;

    public string Grade
    {
        get;
        set
        {
            field = value;
            Data.Grade = value;
            Data.Grade_n = Utils.GetValue(value).ToString();
            StartScore = Utils.GetValue(value);

            if (Data.Gor == "")
            {
                Data.Gor = Utils.GetRating(value).ToString();
                Rating = Utils.GetRating(value);
            }
        }
    } = "30k";

    public int Rating { get; set; } = -900;

    [JsonProperty]
    public Guid Guid { get; private set; } = Guid.NewGuid();

    [JsonIgnore]
    public string FullName => $"{Data.Last_Name} {Data.Name}";

    [JsonProperty]
    public HashSet<sbyte> RoundsPlaying { get; } = [];

    [JsonIgnore]
    public Dictionary<sbyte, Player> Opponents { get; } = [];

    [JsonIgnore]
    public Dictionary<sbyte, Pairing> Pairings { get; } = [];

    [JsonProperty(IsReference = false)]
    public Dictionary<sbyte, sbyte> ColorBalancer { get; } = [];

    [JsonProperty(IsReference = false)]
    public Dictionary<sbyte, sbyte> PairingBalancer { get; } = [];

    public int ByeBalancer { get; set; } = 0;

    public int StartScore { get; set; } = 0;

    [JsonIgnore]
    public bool SharedPlace { get; set; } = false;

    [JsonIgnore]
    public int Place { get; set; } = 0;

    [JsonIgnore]
    public decimal Points { get; set; } = 0M;

    [JsonIgnore]
    public decimal Score { get; set; } = 0M;

    [JsonIgnore]
    public decimal ScoreX { get; set; } = 0M;

    [JsonIgnore]
    public decimal SOS { get; set; } = 0M;

    [JsonIgnore]
    public decimal SOSOS { get; set; } = 0M;

    [JsonIgnore]
    public decimal SODOS { get; set; } = 0M;

    public sbyte CalculateTotalPlayedWhite(sbyte roundNumber)
    {
        sbyte totalPlayedWhite = 0;

        for (sbyte currentRound = 0; currentRound <= roundNumber; currentRound++)
        {
            if (PlayedWhite(currentRound) == 1)
            {
                totalPlayedWhite++;
            }
        }

        return totalPlayedWhite;
    }

    public sbyte CalculatePairingBalancer(sbyte roundNumber)
    {
        sbyte totalPairingBalancer = 0;

        for (sbyte currentRound = 0; currentRound <= roundNumber; currentRound++)
        {
            totalPairingBalancer += GetPairingBalancer(currentRound);
        }

        return totalPairingBalancer;
    }

    public override bool Equals(object? obj) => Equals(obj as Player);

    public bool Equals(Player? other) => other is not null && Guid.Equals(other.Guid);

    public override int GetHashCode() => Guid.GetHashCode();

    public static bool operator ==(Player? left, Player? right)
        => EqualityComparer<Player>.Default.Equals(left, right);

    public static bool operator !=(Player? left, Player? right) => !(left == right);

    public override string? ToString()
        => $"Player {Guid}: {Data.Name} {Data.Last_Name} {Grade}, Rating: {Rating}";

    private sbyte PlayedWhite(sbyte roundNumber)
        => ColorBalancer.TryGetValue(roundNumber, out sbyte playedWhite) ? playedWhite : (sbyte)0;

    private sbyte GetPairingBalancer(sbyte roundNumber)
        => PairingBalancer.GetValueOrDefault(roundNumber);
}