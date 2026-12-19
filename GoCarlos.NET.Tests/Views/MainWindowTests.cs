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

using GoCarlos.NET.Models.Converters;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;

namespace GoCarlos.NET.Tests.Views;

public class MainWindowTests
{
    [Fact]
    public void LicenseMenuItem_UsesInjectedNotificationService()
    {
        RunOnStaThread(() =>
        {
            App application = new();
            application.Resources["RoundIndexToVisibility"] = new RoundIndexToVisibilityConverter();
            TestNotificationService notificationService = new();
            MainWindow window = new(notificationService);
            Grid content = Assert.IsType<Grid>(window.Content);
            Menu menu = Assert.Single(content.Children.OfType<Menu>());
            MenuItem licenseMenuItem = Assert.Single(
                menu.Items.OfType<MenuItem>(),
                item => Equals(item.Header, "Licencia"));

            licenseMenuItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, licenseMenuItem));

            string message = Assert.Single(notificationService.Messages);
            Assert.Contains("Copyright (C) 2023 Boris Dovčík", message);
        });
    }

    private static void RunOnStaThread(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        Thread thread = new(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
