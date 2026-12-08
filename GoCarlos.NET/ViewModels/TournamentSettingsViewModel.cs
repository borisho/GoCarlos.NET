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
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Models.Records;
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.Services.Impl;
using System;
using System.Collections.Specialized;
using System.Linq;
using System.Windows;

namespace GoCarlos.NET.ViewModels;

public sealed partial class TournamentSettingsViewModel : ObservableObject
{
    private readonly ITournamentState _tournamentState;
    private readonly Action _refreshCurrentRound;
    private readonly Action<string> _showSettingsError;
    private readonly Action<SettingsViewModel> _showSettingsDialog;

    public TournamentSettingsViewModel(
        ITournamentState tournamentState,
        Action refreshCurrentRound,
        Action<string> showSettingsError,
        Action<SettingsViewModel>? showSettingsDialog = null)
    {
        ArgumentNullException.ThrowIfNull(tournamentState);
        ArgumentNullException.ThrowIfNull(refreshCurrentRound);
        ArgumentNullException.ThrowIfNull(showSettingsError);

        _tournamentState = tournamentState;
        _refreshCurrentRound = refreshCurrentRound;
        _showSettingsError = showSettingsError;
        _showSettingsDialog = showSettingsDialog ?? (viewModel => new WpfDialogService()
            .ShowSettingsDialog(viewModel));

        _tournamentState.TournamentChanged += OnTournamentChanged;
        ConfigureCurrentTournament();
    }

    public TournamentSettingsViewModel(
        ITournamentState tournamentState,
        Action refreshCurrentRound,
        Action<string> showSettingsError,
        IDialogService dialogService)
        : this(tournamentState,
              refreshCurrentRound,
              showSettingsError,
              viewModel => dialogService.ShowSettingsDialog(viewModel))
    {
    }

    public Visibility MM => CriteriaVisibility(CriteriaType.MMS);
    public Visibility SOS => CriteriaVisibility(CriteriaType.SOS);
    public Visibility SOSOS => CriteriaVisibility(CriteriaType.SSS);
    public Visibility SODOS => CriteriaVisibility(CriteriaType.SDS);

    [RelayCommand]
    private void GoToSettings()
    {
        SettingsViewModel viewModel = new(TournamentSettings
            .FromTournament(_tournamentState.Tournament))
        {
            TryApplySettings = ApplySettings
        };
        _showSettingsDialog(viewModel);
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
            _showSettingsError("Nepodarilo sa aplikovať nastavenia turnaja!\n\n" + ex.Message);
            return false;
        }
    }

    private Visibility CriteriaVisibility(CriteriaType type) => _tournamentState.Tournament.CriteriaSettings
        .Criterias.Any(c => c.Type == type) ? Visibility.Visible : Visibility.Collapsed;

    private void OnTournamentChanged(object? sender, TournamentChangedEventArgs e)
    {
        e.Previous.CriteriaSettings.Criterias.CollectionChanged -= OnCriteriasChanged;
        ConfigureCurrentTournament();
    }

    private void ConfigureCurrentTournament()
    {
        _tournamentState.Tournament.CriteriaSettings.Criterias.CollectionChanged -= OnCriteriasChanged;
        _tournamentState.Tournament.CriteriaSettings.Criterias.CollectionChanged += OnCriteriasChanged;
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
