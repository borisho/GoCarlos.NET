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

using GoCarlos.NET.Services;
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

        try
        {
            await StartHostAsync();
        }
        catch (Exception ex)
        {
            Trace.TraceError("Application host startup failed: {0}", ex);
            _host?.Dispose();
            _host = null;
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
                services.AddSingleton<ITournamentFileService, TournamentFileService>();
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

    protected override async void OnExit(ExitEventArgs e)
    {
        try
        {
            if (_host is not null)
            {
                await _host.StopAsync();
            }

        }
        catch (Exception ex)
        {
            Trace.TraceError("Application host shutdown failed: {0}", ex);
        }
        finally
        {
            _host?.Dispose();
            _host = null;
            base.OnExit(e);
        }
    }
}
