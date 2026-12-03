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

using GoCarlos.NET.Models.Comparers;
using GoCarlos.NET.Models.Converters;
using GoCarlos.NET.Models.Enums;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;

namespace GoCarlos.NET.Models;

internal static class Utils
{
    public static string VERSION => typeof(Utils).Assembly.GetName().Version?.ToString()
        ?? throw new InvalidOperationException("Application version is not set.");
    public const string BYE = "0+";
    public const string QUESTION_MARK = "?";
    public const string EXCLAMATION_MARK = "!";
    public const string EQUALS = "=";
    public const string DASH = "-";
    public const string PLUS = "+";

    private static readonly MutualGameComparer mutualGameComparer = new();

    public static JsonSerializerSettings JsonSerializerSettings { get; } = new()
    {
        Converters = [new DecimalConverter()],
        PreserveReferencesHandling = PreserveReferencesHandling.Objects,
        ReferenceLoopHandling = ReferenceLoopHandling.Serialize,
        Formatting = Formatting.None,
        MaxDepth = 256
    };

    public static Random Random => Random.Shared;

    public static IEnumerable<T> DropLast<T>(this IEnumerable<T> source)
    {
        using var e = source.GetEnumerator();

        if (e.MoveNext())
        {
            for (var value = e.Current; e.MoveNext(); value = e.Current)
            {
                yield return value;
            }
        }
    }

    public static int CalculateHandicap(Player p1, Player p2, int reduction, bool mmBased, bool maxNine)
    {
        int p1GradeN = GetHandicapGrade(p1, mmBased);
        int p2GradeN = GetHandicapGrade(p2, mmBased);

        int handicap = reduction >= 9 ? 0 : Math.Max(0, Math.Abs(p1GradeN - p2GradeN) - reduction);
        return maxNine ? Math.Min(handicap, 9) : handicap;
    }

    public static int GetHandicapGrade(Player p1, bool mmBased) => mmBased
        ? (int)Math.Round(p1.Score, MidpointRounding.AwayFromZero)
        : GetValue(p1.Grade);

    public static T Next<T>(this T source) where T : struct
    {
        if (!typeof(T).IsEnum) return default;

        T[] array = (T[])Enum.GetValues(source.GetType());
        int index = Array.IndexOf<T>(array, source) + 1;
        return (array.Length == index) ? array[0] : array[index];
    }

    public static int GetValue(string? grade)
    {
        return grade?.ToLowerInvariant() switch
        {
            "9p" => 47,
            "8p" => 46,
            "7p" => 45,
            "6p" => 44,
            "5p" => 43,
            "4p" => 42,
            "3p" => 41,
            "2p" => 40,
            "1p" => 39,
            "9d" => 38,
            "8d" => 37,
            "7d" => 36,
            "6d" => 35,
            "5d" => 34,
            "4d" => 33,
            "3d" => 32,
            "2d" => 31,
            "1d" => 30,
            "1k" => 29,
            "2k" => 28,
            "3k" => 27,
            "4k" => 26,
            "5k" => 25,
            "6k" => 24,
            "7k" => 23,
            "8k" => 22,
            "9k" => 21,
            "10k" => 20,
            "11k" => 19,
            "12k" => 18,
            "13k" => 17,
            "14k" => 16,
            "15k" => 15,
            "16k" => 14,
            "17k" => 13,
            "18k" => 12,
            "19k" => 11,
            "20k" => 10,
            "21k" => 9,
            "22k" => 8,
            "23k" => 7,
            "24k" => 6,
            "25k" => 5,
            "26k" => 4,
            "27k" => 3,
            "28k" => 2,
            "29k" => 1,
            "30k" => 0,
            _ => 0,
        };
    }
    public static string GetGrade(int grade_n)
    {
        return grade_n switch
        {
            47 => "9p",
            46 => "8p",
            45 => "7p",
            44 => "6p",
            43 => "5p",
            42 => "4p",
            41 => "3p",
            40 => "2p",
            39 => "1p",
            38 => "9d",
            37 => "8d",
            36 => "7d",
            35 => "6d",
            34 => "5d",
            33 => "4d",
            32 => "3d",
            31 => "2d",
            30 => "1d",
            29 => "1k",
            28 => "2k",
            27 => "3k",
            26 => "4k",
            25 => "5k",
            24 => "6k",
            23 => "7k",
            22 => "8k",
            21 => "9k",
            20 => "10k",
            19 => "11k",
            18 => "12k",
            17 => "13k",
            16 => "14k",
            15 => "15k",
            14 => "16k",
            13 => "17k",
            12 => "18k",
            11 => "19k",
            10 => "20k",
            9 => "21k",
            8 => "22k",
            7 => "23k",
            6 => "24k",
            5 => "25k",
            4 => "26k",
            3 => "27k",
            2 => "28k",
            1 => "29k",
            0 => "30k",
            _ => "30k",
        };
    }
    public static int GetRating(string? grade)
    {
        return grade?.ToLowerInvariant() switch
        {
            "9p" => 2940,
            "8p" => 2910,
            "7p" => 2880,
            "6p" => 2850,
            "5p" => 2820,
            "4p" => 2790,
            "3p" => 2760,
            "2p" => 2730,
            "1p" => 2700,
            "9d" => 2900,
            "8d" => 2800,
            "7d" => 2700,
            "6d" => 2600,
            "5d" => 2500,
            "4d" => 2400,
            "3d" => 2300,
            "2d" => 2200,
            "1d" => 2100,
            "1k" => 2000,
            "2k" => 1900,
            "3k" => 1800,
            "4k" => 1700,
            "5k" => 1600,
            "6k" => 1500,
            "7k" => 1400,
            "8k" => 1300,
            "9k" => 1200,
            "10k" => 1100,
            "11k" => 1000,
            "12k" => 900,
            "13k" => 800,
            "14k" => 700,
            "15k" => 600,
            "16k" => 500,
            "17k" => 400,
            "18k" => 300,
            "19k" => 200,
            "20k" => 100,
            "21k" => 0,
            "22k" => -100,
            "23k" => -200,
            "24k" => -300,
            "25k" => -400,
            "26k" => -500,
            "27k" => -600,
            "28k" => -700,
            "29k" => -800,
            "30k" => -900,
            _ => -900,
        };
    }

    public static string GetGradeFromRating(int rating)
    {
        return rating switch
        {
            >= 2850 => "9d",
            >= 2750 => "8d",
            >= 2650 => "7d",
            >= 2550 => "6d",
            >= 2450 => "5d",
            >= 2350 => "4d",
            >= 2250 => "3d",
            >= 2150 => "2d",
            >= 2050 => "1d",
            >= 1950 => "1k",
            >= 1850 => "2k",
            >= 1750 => "3k",
            >= 1650 => "4k",
            >= 1550 => "5k",
            >= 1450 => "6k",
            >= 1350 => "7k",
            >= 1250 => "8k",
            >= 1150 => "9k",
            >= 1050 => "10k",
            >= 950 => "11k",
            >= 850 => "12k",
            >= 750 => "13k",
            >= 650 => "14k",
            >= 550 => "15k",
            >= 450 => "16k",
            >= 350 => "17k",
            >= 250 => "18k",
            >= 150 => "19k",
            >= 50 => "20k",
            >= -50 => "21k",
            >= -150 => "22k",
            >= -250 => "23k",
            >= -350 => "24k",
            >= -450 => "25k",
            >= -550 => "26k",
            >= -650 => "27k",
            >= -750 => "28k",
            >= -850 => "29k",
            >= -900 => "30k",
            _ => "",
        };
    }

    public static IOrderedEnumerable<Player> GetOrderedPlayerList(
        CriteriaSettings settings, List<Player> players, bool countCurrentRound)
    {

        IOrderedEnumerable<Player> temp = OrderByHelper(settings.Criterias[0], players, countCurrentRound);

        for (int i = 1; i < settings.Criterias.Count; i++)
        {
            temp = ThenByHelper(settings.Criterias[i], temp, countCurrentRound);
        }

        temp = ThenByHelper(CriteriaSettings.AllCriteriaDict[CriteriaType.RAT], temp, countCurrentRound);

        return temp;
    }

    private static IOrderedEnumerable<Player> OrderByHelper(Criteria criteria, List<Player> players, bool countCurrentRound)
    {
        return criteria.Type switch
        {
            CriteriaType.POV => players.OrderByDescending(p => p.Points),
            CriteriaType.MMS => countCurrentRound ? players.OrderByDescending(p => p.ScoreX) : players.OrderByDescending(p => p.Score),
            CriteriaType.RAT => players.OrderByDescending(p => p.Rating),
            CriteriaType.TRD => players.OrderByDescending(p => GetValue(p.Grade)),
            CriteriaType.SOS => players.OrderByDescending(p => p.SOS),
            CriteriaType.SDS => players.OrderByDescending(p => p.SODOS),
            CriteriaType.SSS => players.OrderByDescending(p => p.SOSOS),
            CriteriaType.VZP => players.OrderByDescending(p => p, mutualGameComparer),
            _ => players.OrderByDescending(p => false)
        };
    }

    private static IOrderedEnumerable<Player> ThenByHelper(Criteria criteria, IOrderedEnumerable<Player> players, bool countCurrentRound)
    {
        return criteria.Type switch
        {
            CriteriaType.POV => players.ThenByDescending(p => p.Points),
            CriteriaType.MMS => countCurrentRound ? players.ThenByDescending(p => p.ScoreX) : players.ThenByDescending(p => p.Score),
            CriteriaType.RAT => players.ThenByDescending(p => p.Rating),
            CriteriaType.TRD => players.ThenByDescending(p => GetValue(p.Grade)),
            CriteriaType.SOS => players.ThenByDescending(p => p.SOS),
            CriteriaType.SDS => players.ThenByDescending(p => p.SODOS),
            CriteriaType.SSS => players.ThenByDescending(p => p.SOSOS),
            CriteriaType.VZP => players.ThenByDescending(p => p, mutualGameComparer),
            _ => players
        };
    }

    public static bool IsPlayerPlaceShared(CriteriaSettings settings, Player p1, Player p2, bool countCurrentRound)
    {
        bool c1 = IsPlayerPlaceSharedHelper(settings.Criterias[0], p1, p2, countCurrentRound);
        bool c2 = IsPlayerPlaceSharedHelper(settings.Criterias[1], p1, p2, countCurrentRound);
        bool c3 = IsPlayerPlaceSharedHelper(settings.Criterias[2], p1, p2, countCurrentRound);
        bool c4 = IsPlayerPlaceSharedHelper(settings.Criterias[3], p1, p2, countCurrentRound);
        bool c5 = IsPlayerPlaceSharedHelper(settings.Criterias[4], p1, p2, countCurrentRound);

        return c1 && c2 && c3 && c4 && c5;
    }

    private static bool IsPlayerPlaceSharedHelper(Criteria criteria, Player p1, Player p2, bool countCurrentRound)
    {
        return criteria.Type switch
        {
            CriteriaType.POV => p1.Points == p2.Points,
            CriteriaType.MMS => countCurrentRound ? p1.ScoreX == p2.ScoreX : p1.Score == p2.Score,
            CriteriaType.RAT => p1.Rating == p2.Rating,
            CriteriaType.TRD => p1.Grade == p2.Grade,
            CriteriaType.SOS => p1.SOS == p2.SOS,
            CriteriaType.SDS => p1.SODOS == p2.SODOS,
            CriteriaType.SSS => p1.SOSOS == p2.SOSOS,
            CriteriaType.VZP => mutualGameComparer.Compare(p1, p2) == 0,
            _ => true
        };
    }
}
