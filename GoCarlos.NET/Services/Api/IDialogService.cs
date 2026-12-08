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

public interface IDialogService
{
    void ShowPlayerDialog(PlayerWindowViewModel viewModel, string title, bool modal);
    void ShowPairingDialog(PairingViewModel viewModel);
    void ShowSettingsDialog(SettingsViewModel viewModel);
    bool Confirm(string message, string title);
    void ShowError(string message, string title);
    void ShowMessage(string message, string title);
}
