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

public static class TournamentExportWriter
{
    public static void WriteWallist(TextWriter writer, Tournament tournament, IEnumerable<PlayerViewModel> playerSource)
    {
        PlayerViewModel[] players = [.. playerSource];
        int scoreLength = Math.Max(2, players.Max(p => p.Score.ToString().Length));
        int scoreXLength = Math.Max(3, players.Max(p => p.ScoreX.ToString().Length));
        int sosLength = Math.Max(3, players.Max(p => p.SOS.ToString().Length));
        int sososLength = Math.Max(5, players.Max(p => p.SOSOS.ToString().Length));
        int sodosLength = Math.Max(5, players.Max(p => p.SODOS.ToString().Length));
        int nameLength = Math.Max(4, players.Max(p => p.FullName.Length));
        int clubLength = Math.Max(4, players.Max(p => p.Club.Length));
        int[] roundLengths =
        [
            Math.Max(2, players.Max(p => p.R1.Length)),
            Math.Max(2, players.Max(p => p.R2.Length)),
            Math.Max(2, players.Max(p => p.R3.Length)),
            Math.Max(2, players.Max(p => p.R4.Length)),
            Math.Max(2, players.Max(p => p.R5.Length)),
            Math.Max(2, players.Max(p => p.R6.Length)),
            Math.Max(2, players.Max(p => p.R7.Length)),
            Math.Max(2, players.Max(p => p.R8.Length)),
            Math.Max(2, players.Max(p => p.R9.Length)),
            Math.Max(2, players.Max(p => p.R10.Length)),
        ];

        string ccr = tournament.CountCurrentRound ? "Po " : "Pred ";
        string roundSuffix = tournament.CountCurrentRound ? ". kole - " : ". kolom - ";
        writer.WriteLine("Wallist - " + ccr + (tournament.CurrentRound + 1) + roundSuffix + tournament.Name);
        writer.Write("\n");

        writer.Write("{0, -2} {1, -" + nameLength + "} {2, -" + clubLength + "} {3, -3} {4, -4} ", "Po", "Meno", "Klub", "Tr", "Rt");
        for (int i = 0; i <= tournament.CurrentRound; i++)
        {
            writer.Write("{0, -" + roundLengths[i] + "} ", (i + 1) + ".");
        }

        writer.Write("{0, -3} ", "Bi");
        writer.Write("{0, -3} ", "Pb");
        writer.Write("{0, -4} ", "Body");
        WriteSelectedCriteria(writer, tournament, null, scoreLength, scoreXLength, sosLength, sososLength, sodosLength);
        writer.Write("\n");

        PlayerViewModel? previousPlayer = null;
        foreach (PlayerViewModel player in players)
        {
            string place = previousPlayer is not null && player.Player.SharedPlace ? "" : player.Place.ToString();
            writer.Write("{0, -2} {1, -" + nameLength + "} {2, -" + clubLength + "} {3, -3} {4, -4} ",
                place, player.FullName, player.Club, player.Grade, player.Gor);
            previousPlayer = player;

            for (int i = 0; i <= tournament.CurrentRound; i++)
            {
                writer.Write("{0, -" + roundLengths[i] + "} ", GetRoundResult(player, i));
            }

            writer.Write("{0, -3} ", player.NrW);
            writer.Write("{0, -3} ", player.PairingBalancer);
            writer.Write("{0, -4} ", player.Points);
            WriteSelectedCriteria(writer, tournament, player, scoreLength, scoreXLength, sosLength, sososLength, sodosLength);
            writer.Write("\n");
        }

        writer.WriteLine("\nDátum a čas výpisu: {0:F}", DateTime.Now.ToString());
    }

    public static void WritePairings(TextWriter writer, Tournament tournament, IEnumerable<PairingViewModel> pairingSource)
    {
        PairingViewModel[] pairings = [.. pairingSource];
        int blackLength = Math.Max(6, pairings.Max(p => p.Black.Length));
        int whiteLength = Math.Max(5, pairings.Max(p => p.White.Length));

        writer.WriteLine("Párovanie - " + (tournament.CurrentRound + 1) + ". kolo - " + tournament.Name);
        writer.WriteLine("\n{0, -2} {1, -" + blackLength + "} {2, -" + whiteLength + "} {3, -8} {4, -2} ", "Po", "Čierny", "Biely", "Výsledok", "He");

        foreach (PairingViewModel pairing in pairings)
        {
            writer.WriteLine();
            writer.WriteLine("{0, -2} {1, -" + blackLength + "} {2, -" + whiteLength + "} {3, -8} {4, -2} ",
                pairing.Board, pairing.Black, pairing.White, pairing.Results, pairing.Handicap);
        }

        writer.WriteLine("\nDátum a čas výpisu: {0:F}", DateTime.Now.ToString());
    }

    public static void WriteEgd(TextWriter writer, Tournament tournament, IEnumerable<PlayerViewModel> playerSource)
    {
        PlayerViewModel[] players = [.. playerSource];
        int nameLength = Math.Max(4, players.Max(p => p.FullName.Length));
        int clubLength = Math.Max(4, players.Max(p => p.Club.Length));
        int[] roundLengths =
        [
            players.Max(p => p.R1.Length),
            players.Max(p => p.R2.Length),
            players.Max(p => p.R3.Length),
            players.Max(p => p.R4.Length),
            players.Max(p => p.R5.Length),
            players.Max(p => p.R6.Length),
            players.Max(p => p.R7.Length),
            players.Max(p => p.R8.Length),
            players.Max(p => p.R9.Length),
            players.Max(p => p.R10.Length),
        ];
        int pointsLength = players.Max(p => p.EGDPoints.Length);
        int scoreLength = players.Max(p => p.EGDScore.Length);
        int scoreXLength = players.Max(p => p.EGDScoreX.Length);
        int sosLength = players.Max(p => p.EGDSOS.Length);
        int sososLength = players.Max(p => p.EGDSOSOS.Length);
        int sodosLength = players.Max(p => p.EGDSODOS.Length);

        writer.WriteLine("; EV[" + tournament.Name + "]");

        foreach (PlayerViewModel player in players)
        {
            writer.Write("{0, -2} {1, -" + nameLength + "} {2, -3} {3, -2} {4, -" + clubLength + "} ", player.Place, player.FullName, player.Grade, player.State, player.Club);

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

            for (int i = 0; i < tournament.NumberOfRounds; i++)
            {
                writer.Write("{0, -" + roundLengths[i] + "} ", GetRoundResult(player, i));
            }

            writer.Write("\n");
        }
    }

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

    private static string GetRoundResult(PlayerViewModel player, int round) => round switch
    {
        0 => player.R1,
        1 => player.R2,
        2 => player.R3,
        3 => player.R4,
        4 => player.R5,
        5 => player.R6,
        6 => player.R7,
        7 => player.R8,
        8 => player.R9,
        9 => player.R10,
        _ => "",
    };
}
