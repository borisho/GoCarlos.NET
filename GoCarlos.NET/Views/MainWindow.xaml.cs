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

using GoCarlos.NET.Services.Impl;
using GoCarlos.NET.ViewModels;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;

namespace GoCarlos.NET;

public partial class MainWindow : Window
{
    private readonly ClosingHelper _helper = new();
    private MainViewModel? _subscribedViewModel;

    public MainWindow()
    {
        InitializeComponent();
        Closing += OnClosing;
        DataContextChanged += OnDataContextChanged;
    }

    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_helper.CloseApproved) return;
        e.Cancel = true;
        if (_helper.CloseInProcess) return;

        IsEnabled = false;

        try
        {
            if (DataContext is not MainViewModel viewModel)
            {
                _helper.Reset();
                IsEnabled = true;
                return;
            }

            if (!await _helper.RequestCloseAsync(viewModel.CanCloseAsync))
            {
                IsEnabled = true;
                return;
            }
            await Dispatcher.InvokeAsync(Close);
        }
        catch (Exception ex)
        {
            Trace.TraceError("Waiting for persistence or confirming failed: {0}", ex);
            _helper.Reset();
            IsEnabled = true;

            new WpfDialogService().ShowError("Chyba pri zatváraní turnaja:\n\n" + ex.Message, "Chyba");
        }
    }

    private void LicenseMenuItem_Click(object sender, RoutedEventArgs e)
    {
        new WpfDialogService().ShowMessage(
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
            "Licencia");
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        _subscribedViewModel?.CloseRequested -= OnCloseRequested;
        _subscribedViewModel = e.NewValue as MainViewModel;
        _subscribedViewModel?.CloseRequested += OnCloseRequested;
    }

    private void OnCloseRequested(object? sender, EventArgs e) => Close();
}
