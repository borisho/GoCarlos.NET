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
using GoCarlos.NET.ViewModels;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GoCarlos.NET.Export;

/// <summary>
/// Writes tournament information in wallist, pairing, and EGD text formats.
/// </summary>
public static class TournamentExportWriter
{
    /// <summary>
    /// Writes the complete wallist for the selected tournament rounds.
    /// </summary>
    /// <param name="writer">The text writer that receives the wallist.</param>
    /// <param name="tournament">The tournament whose name and round information are exported.</param>
    /// <param name="playerSource">The ordered player view models to include in the wallist.</param>
    /// <remarks>
    /// The method calculates the column widths from the provided player and round values
    /// before writing the header and player rows.
    /// </remarks>
    public static void WriteWallist(
        TextWriter writer,
        Tournament tournament,
        IEnumerable<PlayerViewModel> playerSource)
    {
        PlayerViewModel[] players = [.. playerSource];

        // Calculate the minimum and maximum-required widths for all displayed values.
        int scoreLength = Math.Max(2, players.Max(p => p.Score.ToString().Length));
        int scoreXLength = Math.Max(3, players.Max(p => p.ScoreX.ToString().Length));
        int sosLength = Math.Max(3, players.Max(p => p.SOS.ToString().Length));
        int sososLength = Math.Max(5, players.Max(p => p.SOSOS.ToString().Length));
        int sodosLength = Math.Max(5, players.Max(p => p.SODOS.ToString().Length));
        int nameLength = Math.Max(4, players.Max(p => p.FullName.Length));
        int clubLength = Math.Max(4, players.Max(p => p.Club.Length));
        int[] roundLengths = [.. Enumerable.Range(0, 10)
            .Select(round => players.Max(player => player.RoundResult(round).Length))];

        // The heading changes depending on whether the current round has been counted.
        string ccr = tournament.CountCurrentRound ? "Po " : "Pred ";
        string roundSuffix = tournament.CountCurrentRound ? ". kole - " : ". kolom - ";
        writer.WriteLine("Wallist - " + ccr + (tournament.CurrentRound + 1) + roundSuffix + tournament.Name);
        writer.Write("\n");

        // Write the wallist column headings.
        writer.Write(
            "{0, -2} {1, -" + nameLength + "} {2, -" + clubLength + "} {3, -3} {4, -4} ",
            "Po", "Meno", "Klub", "Tr", "Rt");
        for (int i = 0; i <= tournament.CurrentRound; i++)
        {
            writer.Write("{0, -" + roundLengths[i] + "} ", (i + 1) + ".");
        }

        writer.Write("{0, -3} ", "Bi");
        writer.Write("{0, -3} ", "Pb");
        writer.Write("{0, -4} ", "Body");
        WriteSelectedCriteria(
            writer,
            tournament,
            null,
            scoreLength,
            scoreXLength,
            sosLength,
            sososLength,
            sodosLength);
        writer.Write("\n");

        // Write one ranked row per player. Shared places are printed only on the first player.
        PlayerViewModel? previousPlayer = null;
        foreach (PlayerViewModel player in players)
        {
            string place = previousPlayer is not null && player.Player.SharedPlace ? "" : player.Place.ToString();
            writer.Write(
                "{0, -2} {1, -" + nameLength + "} {2, -" + clubLength + "} {3, -3} {4, -4} ",
                place,
                player.FullName,
                player.Club,
                player.Grade,
                player.Gor);
            previousPlayer = player;

            for (int i = 0; i <= tournament.CurrentRound; i++)
            {
                writer.Write("{0, -" + roundLengths[i] + "} ", GetRoundResult(player, i));
            }

            writer.Write("{0, -3} ", player.NrW);
            writer.Write("{0, -3} ", player.PairingBalancer);
            writer.Write("{0, -4} ", player.Points);
            WriteSelectedCriteria(
                writer,
                tournament,
                player,
                scoreLength,
                scoreXLength,
                sosLength,
                sososLength,
                sodosLength);
            writer.Write("\n");
        }

        writer.WriteLine("\nDátum a čas výpisu: {0:F}", DateTime.Now.ToString());
    }

    /// <summary>
    /// Writes the pairings for the tournament's current round.
    /// </summary>
    /// <param name="writer">The text writer that receives the pairing list.</param>
    /// <param name="tournament">The tournament whose name and current round are exported.</param>
    /// <param name="pairingSource">The ordered pairing view models to include.</param>
    public static void WritePairings(
        TextWriter writer,
        Tournament tournament,
        IEnumerable<PairingViewModel> pairingSource)
    {
        PairingViewModel[] pairings = [.. pairingSource];

        // Size the player columns from the longest names in the pairing list.
        int blackLength = Math.Max(6, pairings.Max(p => p.Black.Length));
        int whiteLength = Math.Max(5, pairings.Max(p => p.White.Length));

        writer.WriteLine("Párovanie - " + (tournament.CurrentRound + 1) + ". kolo - " + tournament.Name);
        writer.WriteLine(
            "\n{0, -2} {1, -" + blackLength + "} {2, -" + whiteLength + "} {3, -8} {4, -2} ",
            "Po", "Čierny", "Biely", "Výsledok", "He");

        foreach (PairingViewModel pairing in pairings)
        {
            writer.WriteLine();
            writer.WriteLine(
                "{0, -2} {1, -" + blackLength + "} {2, -" + whiteLength + "} {3, -8} {4, -2} ",
                pairing.Board,
                pairing.Black,
                pairing.White,
                pairing.Results,
                pairing.Handicap);
        }

        writer.WriteLine("\nDátum a čas výpisu: {0:F}", DateTime.Now.ToString());
    }

    /// <summary>
    /// Writes tournament player and criteria data in the EGD text format.
    /// </summary>
    /// <param name="writer">The text writer that receives the EGD export.</param>
    /// <param name="tournament">The tournament whose settings and round count are exported.</param>
    /// <param name="playerSource">The ordered player view models to include.</param>
    /// <remarks>
    /// Enabled criteria determine which calculated values are written after the player details.
    /// </remarks>
    public static void WriteEgd(
        TextWriter writer,
        Tournament tournament,
        IEnumerable<PlayerViewModel> playerSource)
    {
        PlayerViewModel[] players = [.. playerSource];

        // Calculate column widths for names, grades, criteria values, and round results.
        int nameLength = Math.Max(4, players.Max(p => p.FullName.Length));
        int clubLength = Math.Max(4, players.Max(p => p.Club.Length));
        int[] roundLengths = [.. Enumerable.Range(0, 10)
            .Select(round => players.Max(player => player.RoundResult(round).Length))];
        int pointsLength = players.Max(p => p.EGDPoints.Length);
        int scoreLength = players.Max(p => p.EGDScore.Length);
        int scoreXLength = players.Max(p => p.EGDScoreX.Length);
        int sosLength = players.Max(p => p.EGDSOS.Length);
        int sososLength = players.Max(p => p.EGDSOSOS.Length);
        int sodosLength = players.Max(p => p.EGDSODOS.Length);

        writer.WriteLine("; EV[" + tournament.Name + "]");

        foreach (PlayerViewModel player in players)
        {
            writer.Write(
                "{0, -2} {1, -" + nameLength + "} {2, -3} {3, -2} {4, -" + clubLength + "} ",
                player.Place,
                player.FullName,
                player.Grade,
                player.State,
                player.Club);

            // Write only values associated with the tournament's selected criteria.
            foreach (Criteria criterion in tournament.CriteriaSettings.Criterias)
            {
                switch (criterion.Type)
                {
                    case CriteriaType.POV:
                        writer.Write("{0, -" + pointsLength + "} ", player.EGDPoints);
                        break;
                    case CriteriaType.MMS:
                        writer.Write("{0, -" + scoreXLength + "} ", player.EGDScoreX);
                        writer.Write("{0, -" + scoreLength + "} ", player.EGDScore);
                        break;
                    case CriteriaType.SOS:
                        writer.Write("{0, -" + sosLength + "} ", player.EGDSOS);
                        break;
                    case CriteriaType.SDS:
                        writer.Write("{0, -" + sodosLength + "} ", player.EGDSODOS);
                        break;
                    case CriteriaType.SSS:
                        writer.Write("{0, -" + sososLength + "} ", player.EGDSOSOS);
                        break;
                }
            }

            // Export every recorded round, not only rounds through the current round.
            for (int i = 0; i < tournament.NumberOfRounds; i++)
            {
                writer.Write("{0, -" + roundLengths[i] + "} ", GetRoundResult(player, i));
            }

            writer.Write("\n");
        }
    }

    /// <summary>
    /// Writes the wallist column values for all selected tournament criteria.
    /// </summary>
    /// <param name="writer">The text writer that receives the criteria values.</param>
    /// <param name="tournament">The tournament containing the criteria selection.</param>
    /// <param name="player">
    /// The player whose values are written. If <see langword="null"/>, criterion labels are written.
    /// </param>
    /// <param name="scoreLength">Minimum width of the score column.</param>
    /// <param name="scoreXLength">Minimum width of the score-X column.</param>
    /// <param name="sosLength">Minimum width of the SOS column.</param>
    /// <param name="sososLength">Minimum width of the SOSOS column.</param>
    /// <param name="sodosLength">Minimum width of the SODOS column.</param>
    private static void WriteSelectedCriteria(
        TextWriter writer,
        Tournament tournament,
        PlayerViewModel? player,
        int scoreLength,
        int scoreXLength,
        int sosLength,
        int sososLength,
        int sodosLength)
    {
        foreach (Criteria criterion in tournament.CriteriaSettings.Criterias)
        {
            switch (criterion.Type)
            {
                case CriteriaType.MMS:
                    writer.Write("{0, -" + scoreXLength + "} ", player is not null ? player.ScoreX : "MMX");
                    writer.Write("{0, -" + scoreLength + "} ", player is not null ? player.Score : "MM");
                    break;
                case CriteriaType.SOS:
                    writer.Write("{0, -" + sosLength + "} ", player is not null ? player.SOS : "SOS");
                    break;
                case CriteriaType.SDS:
                    writer.Write("{0, -" + sodosLength + "} ", player is not null ? player.SODOS : "SODOS");
                    break;
                case CriteriaType.SSS:
                    writer.Write("{0, -" + sososLength + "} ", player is not null ? player.SOSOS : "SOSOS");
                    break;
            }
        }
    }

    /// <summary>
    /// Gets a player's result text for a round.
    /// </summary>
    /// <param name="player">The player whose round result is requested.</param>
    /// <param name="round">The zero-based round index.</param>
    /// <returns>
    /// The formatted round result, or an empty string if the round index is outside 0–9.
    /// </returns>
    private static string GetRoundResult(PlayerViewModel player, int round)
        => round is >= 0 and < 10
            ? player.RoundResult(round)
            : string.Empty;
}
