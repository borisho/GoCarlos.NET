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
using System;
using System.Collections.Generic;

namespace GoCarlos.NET.Models.Validators;

/// <summary>
/// Validates and normalizes settings.
/// </summary>
public static class SettingsValidator
{
    public static TournamentSettings Normalize(
        TournamentSettings settings,
        IEnumerable<Player>? players = null)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (settings.NumberOfRounds is < 1 or > 10)
            throw new ArgumentOutOfRangeException(nameof(settings),
                "Number of rounds must be between 1 and 10.");

        if (string.IsNullOrWhiteSpace(settings.Name))
            throw new ArgumentException("Tournament name must not be empty.", nameof(settings));

        if (settings.HandicapReduction < 0)
            throw new ArgumentOutOfRangeException(nameof(settings),
                "Handicap reduction must not be negative.");

        ValidateMethod(settings.TopGroupPairingMethod, nameof(settings.TopGroupPairingMethod));
        ValidateMethod(settings.PairingMethod, nameof(settings.PairingMethod));
        ValidateMethod(settings.AdditionMethod, nameof(settings.AdditionMethod));

        Criteria c1 = NormalizeCriterion(settings.C1, nameof(settings.C1));
        Criteria c2 = NormalizeCriterion(settings.C2, nameof(settings.C2));
        Criteria c3 = NormalizeCriterion(settings.C3, nameof(settings.C3));
        Criteria c4 = NormalizeCriterion(settings.C4, nameof(settings.C4));
        Criteria c5 = NormalizeCriterion(settings.C5, nameof(settings.C5));

        if (settings.BottomGroupBar < 0)
            throw new ArgumentOutOfRangeException(nameof(settings),
                "Bottom group bar must not be negative.");

        if (settings.TopGroupBar < 0)
            throw new ArgumentOutOfRangeException(nameof(settings),
                "Top group bar must not be negative.");

        if (settings.SuperGroupGap < 0)
            throw new ArgumentOutOfRangeException(nameof(settings),
                "Super group gap must not be negative.");

        decimal minTopGroup;

        try
        {
            minTopGroup = settings.BottomGroupBar + 1;
        }
        catch (OverflowException)
        {
            throw new ArgumentOutOfRangeException(nameof(settings),
                "Bottom group bar leaves no room for the top group bar.");
        }

        if (!settings.AutomaticTopGroupBar && settings.TopGroupBar < minTopGroup)
            throw new ArgumentException("Top group bar must be at least one greater than the bottom group bar.",
                nameof(settings));

        try
        {
            _ = settings.TopGroupBar + 1m + settings.SuperGroupGap;
            if (settings.AutomaticTopGroupBar)
            {
                decimal automaticTopGroup = AutomaticTopGroupBar.Calculate(
                    settings.BottomGroupBar, players ?? []);
                _ = automaticTopGroup + 1m + settings.SuperGroupGap;
            }
        }
        catch (OverflowException)
        {
            throw new ArgumentOutOfRangeException(nameof(settings),
                "Group starting score is too large.");
        }

        return settings with
        {
            Name = settings.Name.Trim(),
            C1 = c1,
            C2 = c2,
            C3 = c3,
            C4 = c4,
            C5 = c5
        };
    }

    private static void ValidateMethod(PairingMethod method, string field)
    {
        if (!Enum.IsDefined(method))
            throw new ArgumentOutOfRangeException(field, "Unknown pairing method.");
    }

    private static Criteria NormalizeCriterion(Criteria criteria, string field)
    {
        ArgumentNullException.ThrowIfNull(criteria, field);
        if (!CriteriaSettings.AllCriteriaDict.TryGetValue(criteria.Type, out Criteria? known)
            || known != criteria)
            throw new ArgumentException("Criteria must match a known definition.", field);
        return known;
    }
}
