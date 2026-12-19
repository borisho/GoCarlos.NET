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

namespace GoCarlos.NET.Models.Records;

public sealed record TournamentSettings(
    string Name,
    sbyte NumberOfRounds,
    int HandicapReduction,
    bool HandicapMaxNine,
    bool AutomaticTopGroupBar,
    decimal SuperGroupGap,
    decimal TopGroupBar,
    decimal BottomGroupBar,
    bool AvoidSameCityPairing,
    bool HandicapBasedMm,
    PairingMethod TopGroupPairingMethod,
    PairingMethod PairingMethod,
    PairingMethod AdditionMethod,
    Criteria C1,
    Criteria C2,
    Criteria C3,
    Criteria C4,
    Criteria C5)
{
    public static TournamentSettings FromTournament(Tournament tournament)
        => new(
            tournament.Name,
            tournament.NumberOfRounds,
            tournament.HandicapReduction,
            tournament.HandicapMaxNine,
            tournament.AutomaticTopGroupBar,
            tournament.SuperGroupGap,
            tournament.TopGroupBar,
            tournament.BottomGroupBar,
            tournament.AvoidSameCityPairing,
            tournament.HandicapBasedMm,
            tournament.TopGroupPairingMethod,
            tournament.PairingMethod,
            tournament.AdditionMethod,
            tournament.CriteriaSettings.Criterias[0],
            tournament.CriteriaSettings.Criterias[1],
            tournament.CriteriaSettings.Criterias[2],
            tournament.CriteriaSettings.Criterias[3],
            tournament.CriteriaSettings.Criterias[4]);
}
