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

namespace GoCarlos.NET.Services.Api;

/// <summary>
/// Shows message boxes to the user: errors, warnings, information and yes/no questions.
/// Using an interface keeps view models independent of the UI framework and allows test fakes.
/// </summary>
/// <remarks>
/// Implementations may show modal UI, so call them on the UI thread.
/// Application windows are opened through <see cref="IDialogService"/> instead.
/// </remarks>
public interface INotificationService
{
    /// <summary>
    /// Tells the user that an operation failed.
    /// </summary>
    /// <param name="message">The message to show to the user.</param>
    /// <param name="title">The text shown in the title bar.</param>
    void ShowError(string message, string title = "Chyba");

    /// <summary>
    /// Warns the user about a problem that does not stop the application,
    /// such as invalid input that was rejected.
    /// </summary>
    /// <param name="message">The message to show to the user.</param>
    /// <param name="title">The text shown in the title bar.</param>
    void ShowWarning(string message, string title = "Upozornenie");

    /// <summary>
    /// Shows an informational message to the user.
    /// </summary>
    /// <param name="message">The information to show.</param>
    /// <param name="title">The text shown in the title bar.</param>
    void ShowMessage(string message, string title);

    /// <summary>
    /// Asks the user a yes/no question and waits for the answer.
    /// </summary>
    /// <param name="message">The question or warning shown to the user.</param>
    /// <param name="title">The text shown in the title bar.</param>
    /// <returns><see langword="true"/> if the user answers yes; otherwise <see langword="false"/>.</returns>
    bool Confirm(string message, string title);
}
