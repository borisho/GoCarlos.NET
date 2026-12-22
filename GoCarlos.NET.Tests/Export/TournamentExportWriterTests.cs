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

using GoCarlos.NET.Export;
using GoCarlos.NET.Export.Records;
using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Egd;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.ViewModels;

namespace GoCarlos.NET.Tests.Export;

public class TournamentExportWriterTests
{
    [Fact]
    public void WriteWallist_WritesExactOutput()
    {
        TournamentExportInfo tournament = new("Cup", 0, 1, false,
            [CriteriaType.MMS, CriteriaType.SOS, CriteriaType.SDS, CriteriaType.SSS]);
        PlayerExportData[] players =
        [
            new(1, false, "Alice Smith", "Club A", "1d", 2100, "US", 1, 0, 3,
                31, 30, 30, 40, 20, "3", "30", "31", "30", "40", "20",
                ["2+/b", "-", "-", "-", "-", "-", "-", "-", "-", "-"]),
            new(1, true, "Bob Jones", "Club B", "1d", 2050, "CA", 2, 1, 2,
                29, 28, 29, 35, 15, "2", "28", "29", "29", "35", "15",
                ["1-/w", "-", "-", "-", "-", "-", "-", "-", "-", "-"]),
        ];
        DateTime exportDateTime = new(2026, 12, 20, 17, 0, 0);
        StringWriter writer = new() { NewLine = "\n" };

        TournamentExportWriter.WriteWallist(writer, tournament, players, exportDateTime);

        string[] expectedLines =
        [
            "Wallist - Pred 1. kolom - Cup",
            "",
            $"{"Po",-2} {"Meno",-11} {"Klub",-6} {"Tr",-3} {"Rt",-4} {"1.",-4} {"Bi",-3} {"Pb",-3} {"Body",-4} {"MMX",-3} {"MM",-2} {"SOS",-3} {"SODOS",-5} {"SOSOS",-5} ",
            $"{1,-2} {"Alice Smith",-11} {"Club A",-6} {"1d",-3} {2100,-4} {"2+/b",-4} {1,-3} {0,-3} {3,-4} {31,-3} {30,-2} {30,-3} {20,-5} {40,-5} ",
            $"{"",-2} {"Bob Jones",-11} {"Club B",-6} {"1d",-3} {2050,-4} {"1-/w",-4} {2,-3} {1,-3} {2,-4} {29,-3} {28,-2} {29,-3} {15,-5} {35,-5} ",
            "",
            $"Dátum a čas výpisu: {exportDateTime}"
        ];

        Assert.Equal(string.Join("\n", expectedLines) + "\n", writer.ToString());
    }

    [Fact]
    public void WritePairings_WritesExactOutput()
    {
        TournamentExportInfo tournament = new("Cup", 0, 1, true, []);
        PairingExportData[] pairings =
        [new(1, "Smith, Alice (1d)", "Jones, Bob (1d)", "1-0(!)", "2")];
        DateTime exportDateTime = new(2026, 12, 20, 17, 0, 0);
        StringWriter writer = new() { NewLine = "\n" };

        TournamentExportWriter.WritePairings(writer, tournament, pairings, exportDateTime);

        string[] expectedLines =
        [
            "Párovanie - Po 1. kole - Cup",
            "",
            $"{"Po",-2} {"Čierny",-17} {"Biely",-15} {"Výsledok",-8} {"He",-2} ",
            "",
            $"{1,-2} {"Smith, Alice (1d)",-17} {"Jones, Bob (1d)",-15} {"1-0(!)",-8} {"2",-2} ",
            "",
            $"Dátum a čas výpisu: {exportDateTime}"
        ];

        Assert.Equal(string.Join("\n", expectedLines) + "\n", writer.ToString());
    }

    [Fact]
    public void WritePairings_BeforeCurrentRoundOmitsResults()
    {
        TournamentExportInfo tournament = new("Cup", 0, 1, false, []);
        PairingExportData[] pairings =
        [new(1, "Smith, Alice (1d)", "Jones, Bob (1d)", "1-0(!)", "2")];
        StringWriter writer = new() { NewLine = "\n" };

        TournamentExportWriter.WritePairings(writer, tournament, pairings, new DateTime(2026, 12, 20, 17, 0, 0));

        string output = writer.ToString();
        Assert.Contains("Párovanie - Pred 1. kolom - Cup", output);
        Assert.Contains("?-?", output);
        Assert.DoesNotContain("1-0(!)", output);
    }

    [Fact]
    public void WriteEgd_WritesExactOutput()
    {
        TournamentExportInfo tournament = new("Cup", 0, 1, false,
            [CriteriaType.POV, CriteriaType.MMS, CriteriaType.SOS, CriteriaType.SDS, CriteriaType.SSS]);
        PlayerExportData[] players =
        [
            new(1, false, "Alice Smith", "Club A", "1d", 2100, "US", 1, 0, 3,
                31, 30, 30, 40, 20, "3", "30", "31", "30", "40", "20",
                ["2+/b", "-", "-", "-", "-", "-", "-", "-", "-", "-"]),
            new(2, false, "Bob Jones", "Club B", "1d", 2050, "CA", 2, 1, 2,
                29, 28, 29, 35, 15, "2", "28", "29", "29", "35", "15",
                ["1-/w", "-", "-", "-", "-", "-", "-", "-", "-", "-"]),
        ];
        StringWriter writer = new() { NewLine = "\n" };

        TournamentExportWriter.WriteEgd(writer, tournament, players);

        string[] expectedLines =
        [
            "; EV[Cup]",
            $"{1,-2} {"Alice Smith",-11} {"1d",-3} {"US",-2} {"Club A",-6} {"3",-1} {"31",-2} {"30",-2} {"30",-2} {"20",-2} {"40",-2} {"2+/b",-4} ",
            $"{2,-2} {"Bob Jones",-11} {"1d",-3} {"CA",-2} {"Club B",-6} {"2",-1} {"29",-2} {"28",-2} {"29",-2} {"15",-2} {"35",-2} {"1-/w",-4} "
        ];

        Assert.Equal(string.Join("\n", expectedLines) + "\n", writer.ToString());
    }

    [Fact]
    public void WriteWallist_WritesTournamentHeaderAndPlayersToTextWriter()
    {
        (Tournament tournament, Player black, Player white) = CreateTournament();
        StringWriter writer = new();

        TournamentExportWriter.WriteWallist(
            writer,
            TournamentExportProjector.ProjectTournament(tournament),
            [
                TournamentExportProjector.ProjectPlayer(new PlayerViewModel(tournament, black)),
                TournamentExportProjector.ProjectPlayer(new PlayerViewModel(tournament, white)),
            ]);

        string output = writer.ToString();
        Assert.Contains("Wallist - Pred 1. kolom - Cup", output);
        Assert.Contains("Meno", output);
        Assert.Contains("MMX", output);
        Assert.Contains("MM", output);
        Assert.Contains("SOS", output);
        Assert.Contains("SODOS", output);
        Assert.Contains("Smith Alice", output);
        Assert.Contains("Jones Bob", output);
        Assert.True(output.IndexOf("Smith Alice", StringComparison.Ordinal)
            < output.IndexOf("Jones Bob", StringComparison.Ordinal));
        Assert.Contains("Dátum a čas výpisu:", output);
    }

    [Fact]
    public void WritePairings_WritesPairingRowsToTextWriter()
    {
        (Tournament tournament, Player black, Player white) = CreateTournament();
        Pairing pairing = new(black, white, 0, "", 0) { BoardNumber = 1 };
        StringWriter writer = new();

        TournamentExportWriter.WritePairings(
            writer,
            TournamentExportProjector.ProjectTournament(tournament),
                [TournamentExportProjector.ProjectPairing(new PairingViewModel(pairing))]);

        string output = writer.ToString();
        Assert.Contains("Párovanie - Pred 1. kolom - Cup", output);
        Assert.Contains("Čierny", output);
        Assert.Contains("Smith, Alice (1d)", output);
        Assert.Contains("Jones, Bob (1d)", output);
        Assert.Contains("?-?", output);
        Assert.Contains("Dátum a čas výpisu:", output);
    }

    [Fact]
    public void WriteEgd_WritesTournamentAndPlayerDataToTextWriter()
    {
        (Tournament tournament, Player black, Player white) = CreateTournament();
        StringWriter writer = new();

        TournamentExportWriter.WriteEgd(
            writer,
            TournamentExportProjector.ProjectTournament(tournament),
            [
                TournamentExportProjector.ProjectPlayer(new PlayerViewModel(tournament, black)),
                TournamentExportProjector.ProjectPlayer(new PlayerViewModel(tournament, white)),
            ]);

        string output = writer.ToString();
        Assert.StartsWith("; EV[Cup]", output);
        Assert.Contains("Smith Alice", output);
        Assert.Contains("Jones Bob", output);
        Assert.Contains("US", output);
        Assert.True(output.IndexOf("Smith Alice", StringComparison.Ordinal)
            < output.IndexOf("Jones Bob", StringComparison.Ordinal));
        Assert.True(output.IndexOf("US", StringComparison.Ordinal)
            < output.IndexOf("CA", StringComparison.Ordinal));
    }

    [Fact]
    public void ProjectPlayer_PreservesDerivedValuesAndAllRoundResults()
    {
        (Tournament tournament, Player player, _) = CreateTournament();
        PlayerViewModel viewModel = new(tournament, player);

        PlayerExportData exportData = TournamentExportProjector.ProjectPlayer(viewModel);

        Assert.Equal(viewModel.Place, exportData.Place);
        Assert.Equal(viewModel.SharedPlace, exportData.SharedPlace);
        Assert.Equal(viewModel.FullName, exportData.FullName);
        Assert.Equal(viewModel.Club, exportData.Club);
        Assert.Equal(viewModel.Grade, exportData.Grade);
        Assert.Equal(viewModel.Gor, exportData.Gor);
        Assert.Equal(viewModel.State, exportData.State);
        Assert.Equal(viewModel.NrW, exportData.NrW);
        Assert.Equal(viewModel.PairingBalancer, exportData.PairingBalancer);
        Assert.Equal(viewModel.Points, exportData.Points);
        Assert.Equal(viewModel.ScoreX, exportData.ScoreX);
        Assert.Equal(viewModel.Score, exportData.Score);
        Assert.Equal(viewModel.SOS, exportData.SOS);
        Assert.Equal(viewModel.SOSOS, exportData.SOSOS);
        Assert.Equal(viewModel.SODOS, exportData.SODOS);
        Assert.Equal(viewModel.EGDPoints, exportData.EGDPoints);
        Assert.Equal(viewModel.EGDScore, exportData.EGDScore);
        Assert.Equal(viewModel.EGDScoreX, exportData.EGDScoreX);
        Assert.Equal(viewModel.EGDSOS, exportData.EGDSOS);
        Assert.Equal(viewModel.EGDSOSOS, exportData.EGDSOSOS);
        Assert.Equal(viewModel.EGDSODOS, exportData.EGDSODOS);
        Assert.Equal(Enumerable.Range(0, 10).Select(viewModel.RoundResult), exportData.RoundResults);
    }

    [Fact]
    public void ProjectTournament_PreservesTournamentHeaderAndCriteriaOrder()
    {
        (Tournament tournament, _, _) = CreateTournament();

        TournamentExportInfo exportInfo = TournamentExportProjector.ProjectTournament(tournament);

        Assert.Equal(tournament.Name, exportInfo.Name);
        Assert.Equal(tournament.CurrentRound, exportInfo.CurrentRound);
        Assert.Equal(tournament.NumberOfRounds, exportInfo.NumberOfRounds);
        Assert.Equal(tournament.CountCurrentRound, exportInfo.CountCurrentRound);
        Assert.Equal(tournament.CriteriaSettings.Criterias.Select(criteria => criteria.Type), exportInfo.Criteria);
    }

    private static (Tournament Tournament, Player Black, Player White) CreateTournament()
    {
        Tournament tournament = new(1) { Name = "Cup" };
        Player black = CreatePlayer("Alice", "Smith", "US");
        Player white = CreatePlayer("Bob", "Jones", "CA");
        tournament.Players.Add(black);
        tournament.Players.Add(white);
        tournament.Rounds[0].AddPlayer(black);
        tournament.Rounds[0].AddPlayer(white);
        return (tournament, black, white);
    }

    private static Player CreatePlayer(string name, string lastName, string country) => new(new EGD_Data
    {
        Name = name,
        Last_Name = lastName,
        Country_Code = country,
        Club = "Club",
        Grade = "1d",
        Gor = "2100",
    }, 1);
}
