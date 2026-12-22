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

namespace GoCarlos.NET.Tests.Models.Validators;

public class SettingsValidatorTests
{
    private static TournamentSettings CreateValid() =>
        TournamentSettings.FromTournament(new Tournament(3)) with
        {
            AutomaticTopGroupBar = false,
            TopGroupBar = 10m,
            BottomGroupBar = 5m
        };

    public static readonly Dictionary<string,
        (Func<TournamentSettings, TournamentSettings> Change,
        string Field)> InvalidCases = new()
        {
            ["Name null"] = (s => s with { Name = null! }, nameof(TournamentSettings.Name)),
            ["Name whitespace"] = (s => s with { Name = " \t " }, nameof(TournamentSettings.Name)),
            ["Rounds 0"] = (s => s with { NumberOfRounds = 0 }, nameof(TournamentSettings.NumberOfRounds)),
            ["Rounds 11"] = (s => s with { NumberOfRounds = 11 }, nameof(TournamentSettings.NumberOfRounds)),
            ["Handicap reduction negative"] = (s => s with { HandicapReduction = -1 }, nameof(TournamentSettings.HandicapReduction)),
            ["Top group method unknown"] = (s => s with { TopGroupPairingMethod = (PairingMethod)999 }, nameof(TournamentSettings.TopGroupPairingMethod)),
            ["Pairing method unknown"] = (s => s with { PairingMethod = (PairingMethod)999 }, nameof(TournamentSettings.PairingMethod)),
            ["Addition method unknown"] = (s => s with { AdditionMethod = (PairingMethod)999 }, nameof(TournamentSettings.AdditionMethod)),
            ["C1 null"] = (s => s with { C1 = null! }, nameof(TournamentSettings.C1)),
            ["C2 null"] = (s => s with { C2 = null! }, nameof(TournamentSettings.C2)),
            ["C3 null"] = (s => s with { C3 = null! }, nameof(TournamentSettings.C3)),
            ["C4 null"] = (s => s with { C4 = null! }, nameof(TournamentSettings.C4)),
            ["C5 null"] = (s => s with { C5 = null! }, nameof(TournamentSettings.C5)),
            ["C1 unknown type"] = (s => s with { C1 = new Criteria((CriteriaType)999, "unknown", "") }, nameof(TournamentSettings.C1)),
            ["C2 altered"] = (s => s with { C2 = s.C2 with { Name = "altered" } }, nameof(TournamentSettings.C2)),
            ["Bottom bar negative"] = (s => s with { BottomGroupBar = -1m }, nameof(TournamentSettings.BottomGroupBar)),
            ["Top bar negative"] = (s => s with { TopGroupBar = -1m }, nameof(TournamentSettings.TopGroupBar)),
            ["Gap negative"] = (s => s with { SuperGroupGap = -1m }, nameof(TournamentSettings.SuperGroupGap)),
            ["Top bar equals bottom"] = (s => s with { TopGroupBar = 5m }, nameof(TournamentSettings.TopGroupBar)),
            ["Top bar below bottom + 1"] = (s => s with { TopGroupBar = 5.9m }, nameof(TournamentSettings.TopGroupBar)),
            ["Bottom bar max"] = (s => s with { BottomGroupBar = decimal.MaxValue }, nameof(TournamentSettings.BottomGroupBar)),
            ["Top bar max"] = (s => s with { TopGroupBar = decimal.MaxValue }, nameof(TournamentSettings.SuperGroupGap)),
            ["Gap max"] = (s => s with { SuperGroupGap = decimal.MaxValue }, nameof(TournamentSettings.SuperGroupGap))
        };

    public static TheoryData<string> InvalidSettings() => [.. InvalidCases.Keys];

    [Theory]
    [MemberData(nameof(InvalidSettings))]
    public void ApplySettings_InvalidValuesRejectBeforeMutation(string caseName)
    {
        (Func<TournamentSettings, TournamentSettings> change, string field) = InvalidCases[caseName];
        TournamentSettings invalid = change(CreateValid());
        Tournament tournament = new(3);
        TournamentSettings before = TournamentSettings.FromTournament(tournament);
        int notifications = 0;
        tournament.CriteriaSettings.Criterias.CollectionChanged += (_, _) => notifications++;

        ArgumentException error = Assert.ThrowsAny<ArgumentException>(() => tournament.ApplySettings(invalid));

        Assert.Equal(caseName, error.ParamName);
        Assert.Equal(before, TournamentSettings.FromTournament(tournament));
        Assert.Equal(3, tournament.Rounds.Count);
        Assert.Equal(0, notifications);
    }

    [Fact]
    public void ApplySettings_TrimsNameAndCanonicalizesEqualDuplicateCriteria()
    {
        Tournament tournament = new(3);
        Criteria known = CriteriaSettings.AllCriteriaDict[CriteriaType.SOS];
        Criteria copy = known with { };
        TournamentSettings settings = TournamentSettings.FromTournament(tournament) with
        {
            Name = "  Cup  ",
            C1 = copy,
            C2 = copy,
            AutomaticTopGroupBar = false,
            TopGroupBar = 6m,
            BottomGroupBar = 5m,
            SuperGroupGap = 0m
        };

        tournament.ApplySettings(settings);

        Assert.Equal("Cup", tournament.Name);
        Assert.NotSame(known, copy);
        Assert.Same(known, tournament.CriteriaSettings.Criterias[0]);
        Assert.Same(known, tournament.CriteriaSettings.Criterias[1]);
    }

    [Fact]
    public void ApplySettings_AutomaticModeAcceptsCurrentZeroBar()
    {
        Tournament tournament = new(3) { TopGroupBar = 0m };

        tournament.ApplySettings(TournamentSettings.FromTournament(tournament) with { Name = "Auto" });

        Assert.Equal("Auto", tournament.Name);
        Assert.Equal(0m, tournament.TopGroupBar);
    }

    [Fact]
    public void ApplySettings_AutomaticPlayerScoreOverflowRejectsBeforeMutation()
    {
        Tournament tournament = new(3) { TopGroupBar = 0m };
        tournament.Players.Add(new Player { Group = Group.Default, StartScore = 200 });
        TournamentSettings before = TournamentSettings.FromTournament(tournament);
        TournamentSettings invalid = before with { Name = "Changed", SuperGroupGap = decimal.MaxValue - 100m };

        ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(() => tournament.ApplySettings(invalid));

        Assert.Equal(nameof(invalid.SuperGroupGap), error.ParamName);
        Assert.Equal(before, TournamentSettings.FromTournament(tournament));
    }

    [Fact]
    public void CanonicalCriteriaRegistry_CannotBeMutated()
    {
        var registry = Assert.IsType<IDictionary<CriteriaType, Criteria>>(CriteriaSettings.AllCriteriaDict, exactMatch: false);
        Assert.Throws<NotSupportedException>(() => registry[CriteriaType.SOS] = new(CriteriaType.SOS, "Changed", ""));
    }
}
