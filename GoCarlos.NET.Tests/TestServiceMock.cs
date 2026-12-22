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

using GoCarlos.NET.Models.Egd;
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.ViewModels;

namespace GoCarlos.NET.Tests;

public sealed class InlineUiDispatcher : IUiDispatcher
{
    public bool CheckAccess() => true;

    public void Post(Action action) => action();
}

public sealed class TestDialogService : IDialogService
{
    public SettingsViewModel? LastSettingsViewModel { get; private set; }
    public List<PlayerWindowViewModel> PlayerWindowViewModels { get; } = [];
    public List<PairingViewModel> PairingViewModels { get; } = [];

    public void ShowPlayerDialog(PlayerWindowViewModel viewModel, string title, bool modal)
        => PlayerWindowViewModels.Add(viewModel);

    public void ShowPairingDialog(PairingViewModel viewModel)
        => PairingViewModels.Add(viewModel);

    public void ShowSettingsDialog(SettingsViewModel viewModel) => LastSettingsViewModel = viewModel;
}

public sealed class TestNotificationService : INotificationService
{
    public Action<string>? OnError { get; set; }
    public Func<string, string, bool>? OnConfirm { get; set; }
    public List<string> Errors { get; } = [];
    public List<string> Warnings { get; } = [];
    public List<string> Messages { get; } = [];
    public void ShowError(string message, string title = "Chyba")
    {
        Errors.Add(message);
        OnError?.Invoke(message);
    }
    public void ShowWarning(string message, string title = "Upozornenie") => Warnings.Add(message);
    public void ShowMessage(string message, string title) => Messages.Add(message);
    public bool Confirm(string message, string title) => OnConfirm?.Invoke(message, title) ?? true;
}

public sealed class TestEgdService : IEgdService
{
    public Task<EGD_Data?> SearchByPinAsync(string pin, CancellationToken token)
        => Task.FromResult<EGD_Data?>(null);
    public Task<EGD_DataList?> SearchByDataAsync(string lastName, string firstName, CancellationToken token)
        => Task.FromResult<EGD_DataList?>(null);
}

public sealed class TestEgdSelectionDialogService : IEgdSelectionDialogService
{
    public EGD_Data? ShowSelection(EGD_Data[] players) => null;
}
