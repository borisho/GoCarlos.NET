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

using GoCarlos.NET.Interfaces;
using GoCarlos.NET.ViewModels;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;

namespace GoCarlos.NET;

public partial class MainWindow : Window, ICloseable
{
    private bool closeAfterSave, closingInProcess;

    public MainWindow()
    {
        InitializeComponent();
        Closing += OnClosing;
    }

    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (closeAfterSave) return;

        if (DataContext is not MainViewModel viewModel) return;

        e.Cancel = true;

        if (closingInProcess) return;

        closingInProcess = true;
        IsEnabled = false;

        try
        {
            await viewModel.WaitForActiveTournamentSaveAsync();
            closeAfterSave = true;
            await Dispatcher.InvokeAsync(Close);
        }
        catch (Exception ex)
        {
            Trace.TraceError("Waiting for the save failed: {0}", ex);
            closeAfterSave = false;
            closingInProcess = false;
            IsEnabled = true;

            MessageBox.Show(
                "Chyba pri ukladaní turnaja:\n\n" + ex.Message,
                "Chyba",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void LicenseMenuItem_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            "Copyright (C) 2023 Boris Dovčík\n\n" +
            "This program is free software: you can redistribute it and/or modify " +
            "it under the terms of the GNU General Public License as published by " +
            "the Free Software Foundation, either version 3 of the License, or " +
            "(at your option) any later version.\n\n" +
            "This program is distributed in the hope that it will be useful, " +
            "but WITHOUT ANY WARRANTY; without even the implied warranty of " +
            "MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the " +
            "GNU General Public License for more details\n\n" +
            "The complete license is available in the LICENSE file. If not, see <https://www.gnu.org/licenses/>",
            "Licencia",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }
}
