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
using GoCarlos.NET.Exceptions;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Models.Records;
using GoCarlos.NET.Services.Api;
using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Windows;

namespace GoCarlos.NET.ViewModels;

/// <summary>
/// View model for opening tournament settings and exposing which criteria sections should be visible.
/// </summary>
/// <remarks>
/// It subscribes to the current criteria collection so <see cref="MM" />, <see cref="SOS" />,
/// <see cref="SOSOS" /> and <see cref="SODOS" /> remain synchronized after settings changes or tournament replacement.
/// </remarks>
public sealed partial class TournamentSettingsViewModel : ObservableObject
{
    /// <summary>The shared tournament state.</summary>
    private readonly ITournamentState _tournamentState;

    /// <summary>The service used to show settings validation and apply errors.</summary>
    private readonly INotificationService _notificationService;

    /// <summary>The dialog service used to open the settings window.</summary>
    private readonly IDialogService _dialogService;

    /// <summary>Callback that refreshes the current round after settings are applied.</summary>
    private readonly Action _refreshCurrentRound;

    /// <summary>The criteria collection currently subscribed to.</summary>
    private ObservableCollection<Criteria>? _subscribedCriterias;

    /// <summary>
    /// Initializes a new instance of the <see cref="TournamentSettingsViewModel"/> class.
    /// </summary>
    /// <param name="tournamentState">The shared tournament state.</param>
    /// <param name="notificationService">The service used to show apply errors.</param>
    /// <param name="dialogService">The service used to open the settings dialog.</param>
    /// <param name="refreshCurrentRound">Refreshes the current round after settings are applied.</param>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    public TournamentSettingsViewModel(
        ITournamentState tournamentState,
        INotificationService notificationService,
        IDialogService dialogService,
        Action refreshCurrentRound)
    {
        ArgumentNullException.ThrowIfNull(tournamentState);
        ArgumentNullException.ThrowIfNull(notificationService);
        ArgumentNullException.ThrowIfNull(dialogService);
        ArgumentNullException.ThrowIfNull(refreshCurrentRound);

        _tournamentState = tournamentState;
        _notificationService = notificationService;
        _dialogService = dialogService;
        _refreshCurrentRound = refreshCurrentRound;

        RefreshTournamentPresentation();
    }

    /// <summary>Gets whether the McMahon-score criteria section is visible.</summary>
    public Visibility MM => CriteriaVisibility(CriteriaType.MMS);

    /// <summary>Gets whether the sum-of-opponents section is visible.</summary>
    public Visibility SOS => CriteriaVisibility(CriteriaType.SOS);

    /// <summary>Gets whether the sum-of-sum-of-opponents section is visible.</summary>
    public Visibility SOSOS => CriteriaVisibility(CriteriaType.SSS);

    /// <summary>Gets whether the sum-of-defeated-opponents section is visible.</summary>
    public Visibility SODOS => CriteriaVisibility(CriteriaType.SDS);

    /// <summary>
    /// Opens the tournament settings window with a callback that applies the selected settings.
    /// </summary>
    [RelayCommand]
    private void GoToSettings()
    {
        SettingsViewModel viewModel = new(
            TournamentSettings.FromTournament(_tournamentState.Tournament),
            _notificationService)
        {
            TryApplySettings = ApplySettings,
        };

        _dialogService.ShowSettingsDialog(viewModel);
    }

    /// <summary>
    /// Applies a tournament settings snapshot and refreshes the current round.
    /// </summary>
    /// <param name="settings">The settings to apply.</param>
    /// <returns><see langword="true"/> if the settings were applied; otherwise <see langword="false"/>.</returns>
    /// <remarks>
    /// Post-commit notification or refresh errors are reported without treating applied settings as rejected.
    /// </remarks>
    internal bool ApplySettings(TournamentSettings settings)
    {
        SettingsNotificationException? notificationException = null;
        try
        {
            _tournamentState.Tournament.ApplySettings(settings);
        }
        catch (SettingsNotificationException ex)
        {
            notificationException = ex;
        }
        catch (Exception ex)
        {
            _notificationService.ShowError(
                "Nepodarilo sa aplikovať nastavenia turnaja!\n\n" + ex.Message);
            return false;
        }

        try
        {
            _refreshCurrentRound();
            if (notificationException is not null)
                NotifyCriteriaVisibilityChanged();
        }
        catch (Exception ex)
        {
            _notificationService.ShowWarning("Nastavenia turnaja boli aplikované ale " +
                "zobrazenie sa nepodarilo obnoviť.\n\n" + ex.Message);
            return true;
        }

        if (notificationException is not null)
            _notificationService.ShowWarning("Nastavenia turnaja boli aplikované ale " +
                "niektoré upozornenia na zmenu zlyhali. Zobrazenie môže byť neaktuálne.\n\n"
                + notificationException.InnerException?.Message);

        return true;
    }

    /// <summary>
    /// Resubscribes to the tournament's criteria collection and refreshes criterion visibility.
    /// </summary>
    /// <remarks>Call this after a tournament replacement or when the criteria collection is rebuilt.</remarks>
    public void RefreshTournamentPresentation()
    {
        _subscribedCriterias?.CollectionChanged -= OnCriteriasChanged;

        _subscribedCriterias = _tournamentState.Tournament.CriteriaSettings.Criterias;
        _subscribedCriterias.CollectionChanged += OnCriteriasChanged;

        NotifyCriteriaVisibilityChanged();
    }

    /// <summary>Determines whether a criterion section is visible.</summary>
    /// <param name="type">The criterion type to look for.</param>
    /// <returns><see cref="Visibility.Visible"/> if configured; otherwise <see cref="Visibility.Collapsed"/>.</returns>
    private Visibility CriteriaVisibility(CriteriaType type) =>
        _tournamentState.Tournament.CriteriaSettings.Criterias
            .Any(criteria => criteria.Type == type)
            ? Visibility.Visible
            : Visibility.Collapsed;

    /// <summary>Refreshes criterion visibility after the subscribed collection changes.</summary>
    /// <param name="sender">The criteria collection.</param>
    /// <param name="e">The collection-change details.</param>
    private void OnCriteriasChanged(
        object? sender,
        NotifyCollectionChangedEventArgs e)
    {
        NotifyCriteriaVisibilityChanged();
    }

    /// <summary>Raises property-change notifications for all criterion visibility properties.</summary>
    private void NotifyCriteriaVisibilityChanged()
    {
        OnPropertyChanged(nameof(MM));
        OnPropertyChanged(nameof(SOS));
        OnPropertyChanged(nameof(SOSOS));
        OnPropertyChanged(nameof(SODOS));
    }
}
