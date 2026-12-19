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
using GoCarlos.NET.Models;
using GoCarlos.NET.ViewModels;

namespace GoCarlos.NET.Tests.Export;

public class TournamentExportWriterTests
{
    [Fact]
    public void WriteWallist_WritesTournamentHeaderAndPlayersToTextWriter()
    {
        (Tournament tournament, Player black, Player white) = CreateTournament();
        StringWriter writer = new();

        TournamentExportWriter.WriteWallist(writer, tournament,
        [
            new PlayerViewModel(tournament, black),
            new PlayerViewModel(tournament, white),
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

        TournamentExportWriter.WritePairings(writer, tournament, [new PairingViewModel(pairing)]);

        string output = writer.ToString();
        Assert.Contains("Párovanie - 1. kolo - Cup", output);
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

        TournamentExportWriter.WriteEgd(writer, tournament,
        [
            new PlayerViewModel(tournament, black),
            new PlayerViewModel(tournament, white),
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
