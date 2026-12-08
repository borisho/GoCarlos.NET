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
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.Services.Impl;
using GoCarlos.NET.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;

namespace GoCarlos.NET;

public partial class App : Application
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _ = StartHostSafelyAsync();
    }
    private async Task StartHostSafelyAsync()
    {
        try
        {
            await StartHostAsync();
        }
        catch (Exception ex)
        {
            Trace.TraceError("Application host startup failed: {0}", ex);
            StopAndDisposeHost();
            MessageBox.Show(
                "Chyba pri spúšťaní aplikácie:\n\n" + ex.Message,
                "Chyba",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    private async Task StartHostAsync()
    {
        _host = Host.CreateDefaultBuilder()
            .ConfigureServices(services =>
            {
                services.AddSingleton<ITournamentExportService, TournamentExportService>();
                services.AddSingleton<ITournamentFileService, TournamentFileService>();
                services.AddSingleton<ITournamentState>(new TournamentState(new Tournament(5)));
                services.AddSingleton<INotificationService, WpfNotificationService>();
                services.AddSingleton<IEgdSelectionDialogService, WpfEgdSelectionDialogService>();
                services.AddSingleton<IEgdService, EgdService>();
                services.AddSingleton<IPairingService>(serviceProvider =>
                    new PairingService(serviceProvider.GetRequiredService<IDialogService>()));
                services.AddSingleton<IDialogService, WpfDialogService>();
                services.AddSingleton<MainViewModel>();
            })
            .Build();

        await _host.StartAsync();

        MainWindow = new MainWindow
        {
            DataContext = _host.Services.GetRequiredService<MainViewModel>()
        };

        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        StopAndDisposeHost();
        base.OnExit(e);
    }

    private void StopAndDisposeHost()
    {
        IHost? host = _host;
        _host = null;

        try
        {
            host?.StopAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Trace.TraceError("Application host shutdown failed: {0}", ex);
        }
        finally
        {
            host?.Dispose();
        }
    }
}
