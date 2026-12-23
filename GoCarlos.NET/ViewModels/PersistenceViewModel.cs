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
using GoCarlos.NET.Models.Records;
using GoCarlos.NET.Persistence;
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.Services.Impl;
using GoCarlos.NET.ViewModels.Records;
using Newtonsoft.Json;
using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace GoCarlos.NET.ViewModels;

/// <summary>
/// Coordinates tournament creation, loading, saving, cancellation and close confirmation.
/// </summary>
/// <remarks>
/// Only one persistence operation can be active at a time. The view model owns no UI implementation;
/// file dialogs and notifications are supplied by services, and tournament state changes are delegated
/// to <see cref="PersistenceCoordinator"/>.
/// </remarks>
public partial class PersistenceViewModel : ObservableObject
{
    private static readonly string TimeoutSeconds = TournamentFileService.DefaultTimeout
        .TotalSeconds.ToString("0", CultureInfo.InvariantCulture);

    /// <summary>The service that loads and saves tournament files.</summary>
    private readonly ITournamentFileService _tournamentFileService;

    /// <summary>The service that chooses open and save file paths.</summary>
    private readonly IFileDialogService _fileDialogService;

    /// <summary>The shared tournament state used for replacements and loaded tournaments.</summary>
    private readonly ITournamentState _tournamentState;

    /// <summary>The service used to confirm destructive actions and show errors.</summary>
    private readonly INotificationService _notificationService;

    /// <summary>The service that recalculates tournament standings.</summary>
    private readonly ICriteriaCalculator _criteriaCalculator;

    /// <summary>Serializes persistence operations and close requests.</summary>
    private readonly PersistenceCoordinator _coordinator = new();

    private TournamentStateSnapshot _cleanBaseline;

    /// <summary>
    /// Initializes a new instance of the <see cref="PersistenceViewModel"/> class.
    /// </summary>
    /// <param name="tournamentFileService">Loads and saves tournaments.</param>
    /// <param name="fileDialogService">Chooses the tournament file path.</param>
    /// <param name="tournamentState">Receives created, loaded or replaced tournaments.</param>
    /// <param name="notificationService">Confirms close/create actions and shows persistence errors.</param>
    /// <param name="criteriaCalculator">Calculates criteria for new tournaments.</param>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    public PersistenceViewModel(
        ITournamentFileService tournamentFileService,
        IFileDialogService fileDialogService,
        ITournamentState tournamentState,
        INotificationService notificationService,
        ICriteriaCalculator criteriaCalculator)
    {
        ArgumentNullException.ThrowIfNull(tournamentFileService);
        ArgumentNullException.ThrowIfNull(fileDialogService);
        ArgumentNullException.ThrowIfNull(tournamentState);
        ArgumentNullException.ThrowIfNull(notificationService);
        ArgumentNullException.ThrowIfNull(criteriaCalculator);

        _tournamentFileService = tournamentFileService;
        _fileDialogService = fileDialogService;
        _tournamentState = tournamentState;
        _notificationService = notificationService;
        _criteriaCalculator = criteriaCalculator;
        _cleanBaseline = TournamentStateSnapshot.Create(_tournamentState.Tournament);
        _tournamentState.TournamentStateChanged += OnTournamentStateChanged;
    }

    /// <summary>Gets or sets whether a load or save operation is currently running.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BarVisibility))]
    [NotifyCanExecuteChangedFor(nameof(CancelActivePersistenceCommand))]
    public partial bool IsPersistenceOperationInProgress { get; set; }

    /// <summary>Gets or sets the persistence progress from 0 to 100.</summary>
    [ObservableProperty]
    public partial int PersistenceProgress { get; set; }

    /// <summary>
    /// Gets or sets the short status text for the active persistence operation.
    /// It becomes an empty string when no operation is running.
    /// </summary>
    [ObservableProperty]
    public partial string PersistenceStatus { get; set; } = string.Empty;

    /// <summary>Gets whether the persistence progress bar and status are visible.</summary>
    public Visibility BarVisibility => IsPersistenceOperationInProgress
        ? Visibility.Visible
        : Visibility.Collapsed;

    /// <summary>
    /// Gets a value indicating whether the tournament state differs from the clean baseline.
    /// </summary>
    public bool HasUnsavedChanges => !TournamentStateSnapshot.Create(
        _tournamentState.Tournament).Equals(_cleanBaseline);

    /// <summary>Gets the coordinator that owns active operations and close approval.</summary>
    internal PersistenceCoordinator Coordinator => _coordinator;

    /// <summary>Gets the tournament state used by persistence operations.</summary>
    internal ITournamentState TournamentState => _tournamentState;

    /// <summary>
    /// Cancels the load or save operation that is currently active.
    /// </summary>
    /// <remarks>Nothing happens if no persistence operation is active.</remarks>
    [RelayCommand(CanExecute = nameof(IsPersistenceOperationInProgress))]
    public void CancelActivePersistence() => _coordinator.CancelActiveOperation();

    /// <summary>
    /// Requests confirmation and starts the close confirmation protocol.
    /// </summary>
    /// <remarks>
    /// A close request waits for active persistence to finish. If another close request is already
    /// waiting, this method delegates that in-progress request to <see cref="PersistenceCoordinator"/>.
    /// </remarks>
    /// <returns>A task that completes with <see langword="true"/> when the application is approved to close.</returns>
    public Task<bool> RequestCloseAsync() => _coordinator.RequestCloseAsync(() =>
        ConfirmIfUnsavedChanges(
            "Ukončiť program? Neuložené zmeny budú stratené!",
            "Ukončiť program", out _));

    /// <summary>
    /// Confirms the action, waits for active persistence to finish and replaces the tournament with a new one.
    /// </summary>
    /// <remarks>
    /// The new tournament has five rounds and calculated criteria. Replacement still may fail if closing
    /// has already been approved or if the UI barrier rejects the change.
    /// </remarks>
    /// <returns>
    /// <see langword="false"/> if the user cancels; <see langword="true"/> if the replacement succeeds,
    /// or if it was replaced but the UI could not be refreshed.
    /// </returns>
    [RelayCommand]
    private async Task<bool> CreateNewTournament()
    {
        using GoCarlosBarrier barrier = _coordinator.AcquireBarrier();
        await barrier.ActivePersistence;

        if (!ConfirmIfUnsavedChanges(
                "Vytvoriť nový turnaj? Neuložené zmeny budú stratené!",
                "Vytvoriť nový turnaj", out _))
        {
            return false;
        }

        Tournament tournament = new(5);
        _criteriaCalculator.Calculate(tournament, tournament.CriteriaRound);
        TournamentStateSnapshot cleanBaseline = TournamentStateSnapshot.Create(tournament);

        try
        {
            return _coordinator.TryReplace(_tournamentState, tournament,
                () => SetCleanBaseline(cleanBaseline));
        }
        catch (Exception ex)
        {
            ShowError("Turnaj bol nahradený, ale nepodarilo sa obnoviť zobrazenie!\n\n" + ex.Message);
            return true;
        }
    }

    /// <summary>
    /// Shows a file picker, loads the selected tournament and applies it to the shared state.
    /// </summary>
    /// <remarks>
    /// User cancellation and caller cancellation are silent. A timeout or file/JSON error is shown to the user.
    /// The loaded tournament is applied only if it still matches the state snapshot taken before loading.
    /// </remarks>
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
                if (path is null || internalToken.IsCancellationRequested)
                    return;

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

            if (loaded is null || internalToken.IsCancellationRequested)
                return;

            const string openConfirmation = "Otvoriť turnaj? Neuložené zmeny budú stratené!";
            const string openTitle = "Otvoriť turnaj";
            while (true)
            {
                if (internalToken.IsCancellationRequested
                || !ReferenceEquals(_tournamentState.Tournament, original))
                    return;

                if (!ConfirmIfUnsavedChanges(openConfirmation, openTitle,
                        out TournamentStateSnapshot? snapshot))
                    return;

                if (internalToken.IsCancellationRequested
                || !ReferenceEquals(_tournamentState.Tournament, original))
                    return;

                TournamentStateSnapshot afterConfirmation;
                try
                {
                    afterConfirmation = TournamentStateSnapshot.Create(_tournamentState.Tournament);
                }
                catch (Exception ex)
                {
                    ShowError("Nepodarilo sa overiť aktuálny turnaj pred jeho nahradením!\n\n" + ex.Message);
                    return;
                }

                if (snapshot is not null && !snapshot.Equals(afterConfirmation))
                    continue;

                break;
            }

            if (internalToken.IsCancellationRequested
                || !ReferenceEquals(_tournamentState.Tournament, original))
                return;

            try
            {
                TournamentStateSnapshot cleanBaseline = TournamentStateSnapshot.Create(loaded);
                _coordinator.TryApplyLoaded(_tournamentState, loaded, original,
                    () => SetCleanBaseline(cleanBaseline));
            }
            catch (Exception ex)
            {
                ShowError("Turnaj bol načítaný, ale nepodarilo sa obnoviť zobrazenie!\n\n" + ex.Message);
            }
        });
    }

    /// <summary>
    /// Shows a file picker and saves the current tournament to the selected path.
    /// </summary>
    /// <remarks>
    /// User cancellation and caller cancellation are silent. Other cancellation timeouts are reported
    /// as timeout errors. JSON preparation and file write errors are shown separately.
    /// </remarks>
    [RelayCommand]
    private async Task SaveTournamentAsync()
    {
        await RunPersistenceOperationAsync("Ukladám turnaj...", async internalToken =>
        {
            Progress<int> progress = new(UpdatePersistenceProgress);

            try
            {
                string? path = _fileDialogService.PickTournamentFileToSave();
                if (path is null || internalToken.IsCancellationRequested)
                    return;

                Tournament tournament = _tournamentState.Tournament;
                TournamentJsonSnapshot savedSnapshot = await _tournamentFileService.SaveTournamentAsync(
                    tournament,
                    path,
                    progress,
                    internalToken);

                if (ReferenceEquals(_tournamentState.Tournament, tournament))
                    SetCleanBaseline(savedSnapshot.StateSnapshot);
            }
            catch (OperationCanceledException) when (internalToken.IsCancellationRequested)
            {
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

    /// <summary>
    /// Starts one persistence operation, sets its progress state and guarantees that state is cleared afterwards.
    /// </summary>
    /// <param name="status">The status shown while the operation is running.</param>
    /// <param name="operation">The work that receives the operation cancellation token.</param>
    /// <remarks>If the coordinator does not accept the operation, this method returns without changing UI state.</remarks>
    private async Task RunPersistenceOperationAsync(string status, Func<CancellationToken, Task> operation)
    {
        if (!_coordinator.TryBeginOperation(out GoCarlosOperation? activeOperation))
            return;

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

    /// <summary>Updates persistence progress while keeping it between 0 and 100.</summary>
    /// <param name="progress">The reported progress value.</param>
    private void UpdatePersistenceProgress(int progress)
        => PersistenceProgress = Math.Clamp(progress, 0, 100);

    /// <summary>Shows a persistence error with the standard error title.</summary>
    /// <param name="message">The error details to show.</param>
    private void ShowError(string message)
        => _notificationService.ShowError(message, "Chyba!");

    private void SetCleanBaseline(TournamentStateSnapshot snapshot)
    {
        _cleanBaseline = snapshot;
        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    private void OnTournamentStateChanged(object? sender, TournamentStateChangedEventArgs e)
        => OnPropertyChanged(nameof(HasUnsavedChanges));

    private bool ConfirmIfUnsavedChanges(
        string message,
        string title,
        out TournamentStateSnapshot? snapshot)
    {
        bool hasUnsavedChanges;
        try
        {
            snapshot = TournamentStateSnapshot.Create(_tournamentState.Tournament);
            hasUnsavedChanges = !snapshot.Equals(_cleanBaseline);
        }
        catch (Exception ex)
        {
            Trace.TraceError("Comparing the tournament with its clean baseline failed: {0}", ex);
            snapshot = null;
            hasUnsavedChanges = true;
        }

        return !hasUnsavedChanges || _notificationService.Confirm(message, title);
    }
}
