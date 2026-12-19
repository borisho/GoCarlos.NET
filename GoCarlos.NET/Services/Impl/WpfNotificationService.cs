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

using GoCarlos.NET.Services.Api;
using System.Windows;

namespace GoCarlos.NET.Services.Impl;

/// <summary>
/// WPF implementation of <see cref="INotificationService"/> that shows messages in a modal <see cref="MessageBox"/>.
/// </summary>
/// <remarks>
/// The message boxes are modal, so call these methods on the UI thread.
/// </remarks>
public sealed class WpfNotificationService : INotificationService
{
    /// <inheritdoc/>
    /// <remarks>Shows a <see cref="MessageBox"/> with an error icon and an OK button.</remarks>
    public void ShowError(string message, string title = "Chyba")
        => MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);

    /// <inheritdoc/>
    /// <remarks>Shows a <see cref="MessageBox"/> with a warning icon and an OK button.</remarks>
    public void ShowWarning(string message, string title = "Upozornenie")
        => MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);

    /// <inheritdoc/>
    /// <remarks>Shows a <see cref="MessageBox"/> with an information icon and an OK button.</remarks>
    public void ShowMessage(string message, string title)
        => MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    /// <inheritdoc/>
    /// <remarks>Shows a <see cref="MessageBox"/> with a warning icon and Yes/No buttons.</remarks>
    public bool Confirm(string message, string title)
        => MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning)
            == MessageBoxResult.Yes;
}
