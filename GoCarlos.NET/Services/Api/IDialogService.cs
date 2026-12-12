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
/// Defines operations for opening application windows.
/// </summary>
/// <remarks>
/// Message boxes (errors, warnings, information, confirmations) are shown through <see cref="INotificationService"/>
/// </remarks>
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
}
