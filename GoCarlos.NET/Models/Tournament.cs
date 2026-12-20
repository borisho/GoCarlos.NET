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

using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Models.Records;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;

namespace GoCarlos.NET.Models;

[JsonObject(IsReference = false)]
[method: JsonConstructor]
public class Tournament()
{
    [JsonProperty(nameof(Rounds), NullValueHandling = NullValueHandling.Ignore)]
    private List<Round> _rounds = [];
    private sbyte _numberOfRounds = 5;

    public Tournament(sbyte numberOfRounds) : this()
    {
        NumberOfRounds = numberOfRounds;
    }

    [JsonProperty]
    public Player ByePlayer { get; private set; } = new() { Group = Group.Bye };

    public string Name { get; set; } = "Turnaj";

    public List<Player> Players { get; set; } = [];
    [JsonIgnore]
    public IReadOnlyList<Round> Rounds => _rounds.AsReadOnly();
    public CriteriaSettings CriteriaSettings { get; set; } = new([
            CriteriaSettings.AllCriteriaDict[CriteriaType.MMS],
            CriteriaSettings.AllCriteriaDict[CriteriaType.SDS],
            CriteriaSettings.AllCriteriaDict[CriteriaType.SOS],
            CriteriaSettings.AllCriteriaDict[CriteriaType.VZP],
            CriteriaSettings.AllCriteriaDict[CriteriaType.NUL]
        ]);

    public PairingMethod TopGroupPairingMethod { get; set; } = PairingMethod.Cross;
    public PairingMethod PairingMethod { get; set; } = PairingMethod.Random;
    public PairingMethod AdditionMethod { get; set; } = PairingMethod.Weakest;

    public bool AvoidSameCityPairing { get; set; } = true;
    public bool HandicapBasedMm { get; set; } = true;
    public bool HandicapMaxNine { get; set; } = true;
    public int HandicapReduction { get; set; } = 2;

    public bool CountCurrentRound { get; set; } = false;
    public sbyte CurrentRound { get; set; } = 0;
    [JsonIgnore]
    public sbyte CriteriaRound => CountCurrentRound ? (sbyte)(CurrentRound + 1) : CurrentRound;
    [JsonIgnore]
    public sbyte NumberOfRounds
    {
        get => _numberOfRounds;
        set
        {
            if (value < 1)
            {
                throw new ArgumentException("Number of rounds must be at least 1!");
            }

            if (value > 10)
            {
                throw new ArgumentException("Number of rounds must be at most 10!");
            }

            _numberOfRounds = value;
            AddOrRemoveRounds();
        }
    }

    [JsonProperty(nameof(NumberOfRounds))]
    private sbyte StoredNumberOfRounds
    {
        get => _numberOfRounds;
        set => _numberOfRounds = value;
    }

    public bool AutomaticTopGroupBar { get; set; } = true;
    public decimal SuperGroupGap { get; set; } = 2M;
    public decimal TopGroupBar { get; set; } = 29M;
    public decimal BottomGroupBar { get; set; } = 0M;

    public void ApplySettings(TournamentSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (settings.NumberOfRounds is < 1 or > 10)
        {
            throw new ArgumentOutOfRangeException(nameof(settings),
                "Number of rounds must be between 1 and 10.");
        }

        if (string.IsNullOrWhiteSpace(settings.Name))
        {
            throw new ArgumentException("Tournament name must not be empty.", nameof(settings));
        }

        if (settings.HandicapReduction < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(settings),
                "Handicap reduction must not be negative.");
        }

        ArgumentNullException.ThrowIfNull(settings.C1);
        ArgumentNullException.ThrowIfNull(settings.C2);
        ArgumentNullException.ThrowIfNull(settings.C3);
        ArgumentNullException.ThrowIfNull(settings.C4);
        ArgumentNullException.ThrowIfNull(settings.C5);

        CriteriaSettings.Criterias[0] = settings.C1;
        CriteriaSettings.Criterias[1] = settings.C2;
        CriteriaSettings.Criterias[2] = settings.C3;
        CriteriaSettings.Criterias[3] = settings.C4;
        CriteriaSettings.Criterias[4] = settings.C5;

        Name = settings.Name;
        NumberOfRounds = settings.NumberOfRounds;
        if (CurrentRound >= NumberOfRounds)
        {
            CurrentRound = (sbyte)(NumberOfRounds - 1);
        }
        HandicapReduction = settings.HandicapReduction;
        HandicapMaxNine = settings.HandicapMaxNine;
        AutomaticTopGroupBar = settings.AutomaticTopGroupBar;
        SuperGroupGap = settings.SuperGroupGap;
        TopGroupBar = settings.TopGroupBar;
        BottomGroupBar = settings.BottomGroupBar;
        AvoidSameCityPairing = settings.AvoidSameCityPairing;
        HandicapBasedMm = settings.HandicapBasedMm;
        TopGroupPairingMethod = settings.TopGroupPairingMethod;
        PairingMethod = settings.PairingMethod;
        AdditionMethod = settings.AdditionMethod;
    }

    private void AddOrRemoveRounds()
    {
        if (_rounds.Count > NumberOfRounds)
        {
            while (_rounds.Count > NumberOfRounds)
            {
                Round round = Rounds[^1];

                foreach (Player player in Players)
                {
                    round.RemovePlayer(player);
                }

                _rounds.RemoveAt(_rounds.Count - 1);
            }
        }
        else
        {
            while (_rounds.Count < NumberOfRounds)
            {
                sbyte roundIndex = (sbyte)_rounds.Count;
                Round round = new(roundIndex);
                _rounds.Add(round);

                foreach (Player player in Players)
                {
                    round.AddPlayer(player);
                }
            }
        }

        ValidateRoundCollection();
    }

    internal void ValidateRoundCollection()
    {
        if (_rounds.Count != NumberOfRounds)
        {
            throw new InvalidOperationException(
                "The tournament round count does not match actual round count.");
        }

        for (int i = 0; i < _rounds.Count; i++)
        {
            Round round = _rounds[i] ?? throw new InvalidOperationException(
                "The tournament cannot contain a null round.");

            if (round.RoundIndex != i)
            {
                throw new InvalidOperationException(
                    $"Round at position {i} has RoundNumber {round.RoundIndex}");
            }
        }
    }

    public void UpdatePlayerPlayingRounds(Player player)
    {
        for (sbyte i = 0; i < _rounds.Count; i++)
        {
            if (player.RoundsPlaying.Contains(i))
            {
                _rounds[i].AddPlayer(player);
            }
            else
            {
                _rounds[i].RemovePlayer(player);
            }
        }
    }

    public bool RemovePlayer(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);

        if (!Players.Remove(player))
        {
            return false;
        }

        foreach (Round round in _rounds)
        {
            round.RemovePlayer(player);
        }

        return true;
    }

    public void UpdatePairingHandicaps()
    {
        foreach (Round round in _rounds)
        {
            foreach (Pairing pairing in round.Pairings)
            {
                if (pairing.Result.Equals(Result.NONE))
                {
                    pairing.Handicap = Utils.CalculateHandicap(
                        pairing.Black,
                        pairing.White,
                        HandicapReduction,
                        HandicapBasedMm,
                        HandicapMaxNine);
                }
            }
        }
    }

}
