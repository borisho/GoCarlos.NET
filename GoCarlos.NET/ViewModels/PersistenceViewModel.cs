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

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GoCarlos.NET.Models;
using GoCarlos.NET.Persistence;
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.Services.Impl;
using Newtonsoft.Json;
using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace GoCarlos.NET.ViewModels;

public partial class PersistenceViewModel : ObservableObject
{
    private static readonly string TimeoutSeconds = TournamentFileService.DefaultTimeout
        .TotalSeconds.ToString("0", CultureInfo.InvariantCulture);

    private readonly ITournamentFileService _tournamentFileService;
    private readonly IFileDialogService _fileDialogService;
    private readonly ITournamentState _tournamentState;
    private readonly INotificationService _notificationService;
    private readonly PersistenceCoordinator _coordinator = new();

    public PersistenceViewModel(
        ITournamentFileService tournamentFileService,
        IFileDialogService fileDialogService,
        ITournamentState tournamentState,
        INotificationService notificationService)
    {
        ArgumentNullException.ThrowIfNull(tournamentFileService);
        ArgumentNullException.ThrowIfNull(fileDialogService);
        ArgumentNullException.ThrowIfNull(tournamentState);
        ArgumentNullException.ThrowIfNull(notificationService);

        _tournamentFileService = tournamentFileService;
        _fileDialogService = fileDialogService;
        _tournamentState = tournamentState;
        _notificationService = notificationService;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BarVisibility))]
    [NotifyCanExecuteChangedFor(nameof(CancelActivePersistenceCommand))]
    public partial bool IsPersistenceOperationInProgress { get; set; }

    [ObservableProperty]
    public partial int PersistenceProgress { get; set; }

    [ObservableProperty]
    public partial string PersistenceStatus { get; set; } = string.Empty;

    public Visibility BarVisibility => IsPersistenceOperationInProgress ? Visibility.Visible : Visibility.Collapsed;

    internal PersistenceCoordinator Coordinator => _coordinator;
    internal ITournamentState TournamentState => _tournamentState;

    [RelayCommand(CanExecute = nameof(IsPersistenceOperationInProgress))]
    public void CancelActivePersistence() => _coordinator.CancelActiveOperation();

    [RelayCommand]
    private async Task<bool> CreateNewTournament()
    {
        if (!_notificationService.Confirm("Vytvoriť nový turnaj? Neuložené zmeny budú stratené!",
            "Vytvoriť nový turnaj")) return false;
        using GoCarlosBarrier barrier = _coordinator.AcquireBarrier();
        await barrier.ActivePersistence;

        Tournament tournament = new(5);
        tournament.CalculateCriteria(tournament.CriteriaRound);

        try
        {
            return _coordinator.TryReplace(_tournamentState, tournament);
        }
        catch (Exception ex)
        {
            ShowError("Turnaj bol nahradený, ale nepodarilo sa obnoviť zobrazenie!\n\n" + ex.Message);
            return true;
        }
    }

    [RelayCommand]
    private async Task LoadTournamentAsync()
    {
        await RunPersistenceOperationAsync("Načítavam turnaj...", async internalToken =>
        {
            Progress<int> progress = new(UpdatePersistenceProgress);
            Tournament original = _tournamentState.Tournament;
            Tournament? loaded;

            try
            {
                string? path = _fileDialogService.PickTournamentFileToOpen();
                if (path is null || internalToken.IsCancellationRequested) return;

                loaded = await _tournamentFileService.LoadTournamentAsync(path, progress, internalToken);
            }
            catch (OperationCanceledException) when (internalToken.IsCancellationRequested)
            {
                return;
            }
            catch (OperationCanceledException)
            {
                ShowError($"Nepodarilo sa načítať turnaj zo súboru: operácia trvala viac ako {TimeoutSeconds} sekúnd.");
                return;
            }
            catch (Exception ex)
            {
                ShowError("Nepodarilo sa načítať turnaj zo súboru!\n\n" + ex.Message);
                return;
            }

            if (loaded is null || internalToken.IsCancellationRequested) return;
            try
            {
                _coordinator.TryApplyLoaded(_tournamentState, loaded, original);
            }
            catch (Exception ex)
            {
                ShowError("Turnaj bol načítaný, ale nepodarilo sa obnoviť zobrazenie!\n\n" + ex.Message);
            }
        });
    }

    [RelayCommand]
    private async Task SaveTournamentAsync()
    {
        await RunPersistenceOperationAsync("Ukladám turnaj...", async internalToken =>
        {
            Progress<int> progress = new(UpdatePersistenceProgress);

            try
            {
                string? path = _fileDialogService.PickTournamentFileToSave();
                if (path is null || internalToken.IsCancellationRequested) return;
                await _tournamentFileService.SaveTournamentAsync(_tournamentState
                    .Tournament, path, progress, internalToken);
            }
            catch (OperationCanceledException) when (internalToken.IsCancellationRequested)
            {
                return;
            }
            catch (OperationCanceledException)
            {
                ShowError($"Nepodarilo sa uložiť turnaj do súboru: operácia trvala dlhšie ako {TimeoutSeconds} sekúnd.");
            }
            catch (JsonException ex)
            {
                ShowError("Nepodarilo sa pripraviť alebo serializovať turnaj!\n\n" + ex.Message);
            }
            catch (Exception ex)
            {
                ShowError("Nepodarilo sa uložiť turnaj do súboru!\n\n" + ex.Message);
            }
        });
    }

    public Task<bool> RequestCloseAsync() => _coordinator.RequestCloseAsync(() => _notificationService.Confirm(
        "Ukončiť program? Neuložené zmeny budú stratené!", "Ukončiť program"));

    private async Task RunPersistenceOperationAsync(string status, Func<CancellationToken, Task> operation)
    {
        if (!_coordinator.TryBeginOperation(out GoCarlosOperation? activeOperation)) return;
        try
        {
            PersistenceProgress = 0;
            PersistenceStatus = status;
            IsPersistenceOperationInProgress = true;
            await operation(activeOperation.Token);
        }
        finally
        {
            IsPersistenceOperationInProgress = false;
            PersistenceProgress = 100;
            PersistenceStatus = string.Empty;
            activeOperation.Dispose();
        }
    }

    private void UpdatePersistenceProgress(int progress) => PersistenceProgress = Math.Clamp(progress, 0, 100);

    private void ShowError(string message) => _notificationService.ShowError(message, "Chyba!");
}
