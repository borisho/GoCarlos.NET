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
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.ViewModels;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;

namespace GoCarlos.NET.Services.Impl;

public sealed class TournamentExportService : ITournamentExportService
{
    public bool ExportWallist(Tournament tournament, IEnumerable<PlayerViewModel> players)
    {
        PlayerViewModel[] snapshot = players as PlayerViewModel[] ?? [.. players];
        if (snapshot.Length == 0)
        {
            ShowEmpty("Prázdny wallist!");
            return false;
        }

        return ExportToFile(writer => TournamentExportWriter.WriteWallist(writer, tournament, snapshot));
    }

    public bool ExportPairings(Tournament tournament, IEnumerable<PairingViewModel> pairings)
    {
        PairingViewModel[] snapshot = pairings as PairingViewModel[] ?? [.. pairings];
        if (snapshot.Length == 0)
        {
            ShowEmpty("Prázdne párovanie!");
            return false;
        }

        return ExportToFile(writer => TournamentExportWriter.WritePairings(writer, tournament, snapshot));
    }

    public bool ExportEgd(Tournament tournament, IEnumerable<PlayerViewModel> players)
    {
        PlayerViewModel[] snapshot = players as PlayerViewModel[] ?? [.. players];
        if (snapshot.Length == 0)
        {
            ShowEmpty("Prázdny wallist!");
            return false;
        }

        return ExportToFile(writer => TournamentExportWriter.WriteEgd(writer, tournament, snapshot));
    }

    private static void ShowEmpty(string message) => MessageBox.Show(message,
        "Výpis", MessageBoxButton.OK, MessageBoxImage.Information);

    private static bool ExportToFile(Action<StreamWriter> write)
    {
        SaveFileDialog dialog = new()
        {
            Title = "Exportovať do",
            DefaultExt = ".txt",
            Filter = "Text documents (.txt)|*.txt"
        };

        if (dialog.ShowDialog() != true) return false;

        using Stream stream = dialog.OpenFile();
        using StreamWriter writer = new(stream);
        write(writer);
        return true;
    }
}
