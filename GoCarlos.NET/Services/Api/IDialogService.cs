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

using GoCarlos.NET.ViewModels;

namespace GoCarlos.NET.Services.Api;

/// <summary>
/// Defines operations for displaying application windows and modal message dialogs.
/// </summary>
public interface IDialogService
{
    /// <summary>
    /// Shows the player editing dialog using the specified view model and title.
    /// </summary>
    /// <param name="viewModel">The view model that supplies and receives the player dialog state.</param>
    /// <param name="title">The text displayed in the dialog title bar.</param>
    /// <param name="modal"><see langword="true"/> to open the dialog modally; otherwise <see langword="false"/>.</param>
    void ShowPlayerDialog(PlayerWindowViewModel viewModel, string title, bool modal);

    /// <summary>
    /// Shows the dialog used to edit or inspect a pairing.
    /// </summary>
    /// <param name="viewModel">The pairing view model displayed in the dialog.</param>
    void ShowPairingDialog(PairingViewModel viewModel);

    /// <summary>
    /// Shows the application settings dialog.
    /// </summary>
    /// <param name="viewModel">The view model that supplies and updates the settings.</param>
    void ShowSettingsDialog(SettingsViewModel viewModel);

    /// <summary>
    /// Displays a confirmation question and waits for the user's decision.
    /// </summary>
    /// <param name="message">The question or warning presented to the user.</param>
    /// <param name="title">The text displayed in the dialog title bar.</param>
    /// <returns><see langword="true"/> if the user confirms; otherwise <see langword="false"/>.</returns>
    bool Confirm(string message, string title);

    /// <summary>
    /// Displays an error message to the user.
    /// </summary>
    /// <param name="message">The error details to display.</param>
    /// <param name="title">The text displayed in the dialog title bar.</param>
    void ShowError(string message, string title);

    /// <summary>
    /// Displays an informational message to the user.
    /// </summary>
    /// <param name="message">The information to display.</param>
    /// <param name="title">The text displayed in the dialog title bar.</param>
    void ShowMessage(string message, string title);
}
