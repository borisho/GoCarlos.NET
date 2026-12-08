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
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Models.Records;
using GoCarlos.NET.Services.Api;
using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Windows;

namespace GoCarlos.NET.ViewModels;

public sealed partial class TournamentSettingsViewModel : ObservableObject
{
    private readonly ITournamentState _tournamentState;
    private readonly INotificationService _notificationService;
    private readonly IDialogService _dialogService;
    private readonly Action _refreshCurrentRound;

    private ObservableCollection<Criteria>? _subscribedCriterias;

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

    public Visibility MM => CriteriaVisibility(CriteriaType.MMS);
    public Visibility SOS => CriteriaVisibility(CriteriaType.SOS);
    public Visibility SOSOS => CriteriaVisibility(CriteriaType.SSS);
    public Visibility SODOS => CriteriaVisibility(CriteriaType.SDS);

    [RelayCommand]
    private void GoToSettings()
    {
        SettingsViewModel viewModel = new(TournamentSettings
            .FromTournament(_tournamentState.Tournament), _notificationService)
        {
            TryApplySettings = ApplySettings
        };
        _dialogService.ShowSettingsDialog(viewModel);
    }

    internal bool ApplySettings(TournamentSettings settings)
    {
        try
        {
            _tournamentState.Tournament.ApplySettings(settings);
            _refreshCurrentRound();
            return true;
        }
        catch (Exception ex)
        {
            _notificationService.ShowError("Nepodarilo sa aplikovať nastavenia turnaja!\n\n" + ex.Message);
            return false;
        }
    }

    private Visibility CriteriaVisibility(CriteriaType type) => _tournamentState.Tournament.CriteriaSettings
        .Criterias.Any(c => c.Type == type) ? Visibility.Visible : Visibility.Collapsed;

    public void RefreshTournamentPresentation()
    {
        _subscribedCriterias?.CollectionChanged -= OnCriteriasChanged;
        _subscribedCriterias = _tournamentState.Tournament.CriteriaSettings.Criterias;
        _subscribedCriterias.CollectionChanged += OnCriteriasChanged;
        NotifyCriteriaVisibilityChanged();
    }

    private void OnCriteriasChanged(object? sender, NotifyCollectionChangedEventArgs e) => NotifyCriteriaVisibilityChanged();

    private void NotifyCriteriaVisibilityChanged()
    {
        OnPropertyChanged(nameof(MM));
        OnPropertyChanged(nameof(SOS));
        OnPropertyChanged(nameof(SOSOS));
        OnPropertyChanged(nameof(SODOS));
    }
}
