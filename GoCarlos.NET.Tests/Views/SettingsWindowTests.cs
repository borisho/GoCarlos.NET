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
using GoCarlos.NET.Models.Records;
using GoCarlos.NET.ViewModels;
using System.Runtime.ExceptionServices;

namespace GoCarlos.NET.Tests.Views;

public class SettingsWindowTests
{
    [Fact]
    public void CloseViaWindow_LikeTheXButton_ClosesWithoutThrowing()
    {
        RunOnStaThread(() =>
        {
            SettingsWindow window = CreateShownWindow(out _);
            bool closed = false;
            window.Closed += (_, _) => closed = true;

            window.Close(); // Same path as clicking X: OnClosing runs the Cancel command.

            Assert.True(closed);
        });
    }

    [Fact]
    public void CancelCommand_ClosesWindow()
    {
        RunOnStaThread(() =>
        {
            SettingsWindow window = CreateShownWindow(out SettingsViewModel viewModel);
            bool closed = false;
            window.Closed += (_, _) => closed = true;

            viewModel.CancelCommand.Execute(null);

            Assert.True(closed);
        });
    }

    private static SettingsWindow CreateShownWindow(out SettingsViewModel viewModel)
    {
        viewModel = new SettingsViewModel(
            TournamentSettings.FromTournament(new Tournament(5)), new TestNotificationService());
        SettingsWindow window = new(viewModel)
        {
            ShowActivated = false,
            ShowInTaskbar = false,
            WindowStartupLocation = System.Windows.WindowStartupLocation.Manual,
            Left = -10000,
            Top = -10000,
        };
        window.Show();
        return window;
    }

    private static void RunOnStaThread(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        Thread thread = new(() =>
        {
            try { action(); }
            catch (Exception ex) { failure = ExceptionDispatchInfo.Capture(ex); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
