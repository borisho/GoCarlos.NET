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
using System.Windows.Threading;

namespace GoCarlos.NET;

public partial class App : Application
{
    private IHost? _host;
    private bool _showingUnhandledError;

    protected override async void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        base.OnStartup(e);
        _ = StartHostSafelyAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException -= OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;

        StopAndDisposeHost();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Trace.TraceError("Unhandled UI exception: {0}", e.Exception);
        e.Handled = true;

        if (_showingUnhandledError)
        {
            return;
        }

        _showingUnhandledError = true;
        try
        {
            MessageBox.Show(
                "Nastala nečakaná chyba. Odporúčam uložiť turnaj do nového súboru a reštartovať program.\n\n"
                    + e.Exception.Message,
                "Chyba",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            _showingUnhandledError = false;
        }
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e) =>
        Trace.TraceError("Unhandled exception (terminating: {0}): {1}", e.IsTerminating, e.ExceptionObject);

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Trace.TraceError("Unobserved task exception: {0}", e.Exception);
        e.SetObserved();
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
        _host = CreateHostBuilder().Build();

        await _host.StartAsync();

        MainWindow = new MainWindow(_host.Services.GetRequiredService<INotificationService>())
        {
            DataContext = _host.Services.GetRequiredService<MainViewModel>()
        };

        MainWindow.Show();
    }

    internal static IHostBuilder CreateHostBuilder()
        => Host.CreateDefaultBuilder()
            .UseDefaultServiceProvider((_, options) =>
            {
                options.ValidateOnBuild = true;
                options.ValidateScopes = true;
            })
            .ConfigureServices((_, services) => AddGoCarlosServices(services));

    internal static void AddGoCarlosServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<ITournamentExportService, TournamentExportService>();
        services.AddSingleton<ITournamentFileService, TournamentFileService>();
        services.AddSingleton<ITournamentState>(provider =>
        {
            Tournament tournament = new(5);
            // Needed for automatic top group bar
            provider.GetRequiredService<ICriteriaCalculator>()
                .Calculate(tournament, tournament.CriteriaRound);
            return new TournamentState(tournament);
        });
        services.AddSingleton<IFileDialogService, WpfFileDialogService>();
        services.AddSingleton<INotificationService, WpfNotificationService>();
        services.AddSingleton<IEgdSelectionDialogService, WpfEgdSelectionDialogService>();
        services.AddSingleton<IEgdService, EgdService>();
        services.AddSingleton<IUiDispatcher>(_ => new WpfUiDispatcher(Dispatcher.CurrentDispatcher));
        services.AddSingleton<IPairingService, PairingService>();
        services.AddSingleton<ICriteriaCalculator, CriteriaCalculator>();
        services.AddSingleton<IDialogService, WpfDialogService>();
        services.AddSingleton<PersistenceViewModel>();
        services.AddSingleton<MainViewModel>();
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
