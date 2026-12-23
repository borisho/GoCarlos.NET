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

using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Models.Records;
using GoCarlos.NET.Persistence;
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.Services.Impl;
using GoCarlos.NET.Tests.Services;
using GoCarlos.NET.ViewModels;

namespace GoCarlos.NET.Tests.ViewModels;

public class SettingsViewModelTests
{
    // Save validation and application

    [Fact]
    public void Save_InvalidNumericFields_LeavesTournamentUnchangedAndWindowOpen()
    {
        MainViewModel mainViewModel = CreateTestMainViewModel(new NoOpTournamentFileService());
        mainViewModel.Round.GoToAndRefreshRound(3);
        Tournament tournament = mainViewModel.Tournament;
        decimal originalTopGroupBar = tournament.TopGroupBar;
        Criteria originalCriterion = tournament.CriteriaSettings.Criterias[0];
        FakeNotificationService notifications = new();
        SettingsViewModel viewModel = new(tournament, notifications)
        {
            Name = "Changed name",
            AvoidSameCityPairing = false,
            NumberOfRounds = "invalid",
            HandicapReduction = "-1",
            SuperGroupGap = "invalid",
            TopGroupBar = "invalid",
            BottomGroupBar = "invalid",
            C1 = CriteriaSettings.AllCriteriaDict[CriteriaType.NUL],
        };

        int closeRequests = 0;
        viewModel.CloseRequested += OnCloseRequested;

        viewModel.SaveCommand.Execute(null);

        Assert.Single(notifications.Errors);
        Assert.Contains("nastaviť", notifications.Errors[0]);
        Assert.Contains("hendikepu", notifications.Errors[0]);
        Assert.Contains("SuperGroup", notifications.Errors[0]);
        Assert.Contains("TopGroup", notifications.Errors[0]);
        Assert.Contains("BottomGroup", notifications.Errors[0]);
        Assert.Equal("Turnaj", tournament.Name);
        Assert.True(tournament.AvoidSameCityPairing);
        Assert.Equal(5, tournament.NumberOfRounds);
        Assert.Equal(2, tournament.HandicapReduction);
        Assert.Equal(2m, tournament.SuperGroupGap);
        Assert.Equal(originalTopGroupBar, tournament.TopGroupBar);
        Assert.Same(originalCriterion, tournament.CriteriaSettings.Criterias[0]);
        Assert.Equal(3, mainViewModel.Round.CurrentRoundNumber);
        Assert.Equal(0, closeRequests);

        viewModel.CloseRequested -= OnCloseRequested;

        void OnCloseRequested(object? sender, EventArgs e) => closeRequests++;
    }

    [Fact]
    public void Save_ValidValues_PublishesSettingsAndRequestsClose()
    {
        MainViewModel mainViewModel = CreateTestMainViewModel(new NoOpTournamentFileService());
        Tournament tournament = mainViewModel.Tournament;
        FakeNotificationService notifications = new();
        SettingsViewModel viewModel = new(tournament, notifications)
        {
            Name = "Updated tournament",
            NumberOfRounds = "2",
            HandicapReduction = "0",
            SuperGroupGap = "3.5",
            TopGroupBar = "28",
            BottomGroupBar = "1",
            AvoidSameCityPairing = false,
            HandicapBasedMm = false,
            HandicapMaxNine = false,
            AutomaticTopGroupBar = false,
        };

        TournamentSettings? saved = null;
        int closeRequests = 0;
        viewModel.TryApplySettings = settings =>
        {
            saved = settings;
            return true;
        };
        viewModel.CloseRequested += OnCloseRequested;

        viewModel.SaveCommand.Execute(null);

        Assert.NotNull(saved);
        Assert.Equal("Updated tournament", saved.Name);
        Assert.Equal(2, saved.NumberOfRounds);
        Assert.Equal(0, saved.HandicapReduction);
        Assert.Equal(3.5m, saved.SuperGroupGap);
        Assert.Equal(28m, saved.TopGroupBar);
        Assert.Equal(1m, saved.BottomGroupBar);
        Assert.False(saved.AvoidSameCityPairing);
        Assert.False(saved.HandicapBasedMm);
        Assert.False(saved.HandicapMaxNine);
        Assert.False(saved.AutomaticTopGroupBar);
        Assert.Equal("Turnaj", tournament.Name);
        Assert.Equal(5, tournament.NumberOfRounds);
        Assert.Equal(1, closeRequests);

        viewModel.CloseRequested -= OnCloseRequested;

        void OnCloseRequested(object? sender, EventArgs e) => closeRequests++;
    }

    [Fact]
    public void Save_WhenApplicationFails_RemainsDirtyAndOpen()
    {
        TournamentSettings initial = CreateInitialSettings();
        SettingsViewModel viewModel = new(initial, new FakeNotificationService())
        {
            Name = "Changed",
            TryApplySettings = _ => false,
        };

        int closeRequests = 0;
        viewModel.CloseRequested += OnCloseRequested;

        viewModel.SaveCommand.Execute(null);

        Assert.True(viewModel.IsDirty);
        Assert.Equal(0, closeRequests);

        viewModel.CloseRequested -= OnCloseRequested;

        void OnCloseRequested(object? sender, EventArgs e) => closeRequests++;
    }

    [Fact]
    public void Save_MarksViewModelClean()
    {
        MainViewModel mainViewModel = CreateTestMainViewModel(new NoOpTournamentFileService());
        FakeNotificationService notifications = new();
        SettingsViewModel viewModel = new(mainViewModel.Tournament, notifications)
        {
            Name = "Updated tournament",
            NumberOfRounds = "2",
            HandicapReduction = "0",
            SuperGroupGap = "2",
            TopGroupBar = "29",
            BottomGroupBar = "0",
        };

        Assert.True(viewModel.IsDirty);

        viewModel.SaveCommand.Execute(null);

        Assert.False(viewModel.IsDirty);
        Assert.False(viewModel.SaveCommand.CanExecute(null));
    }

    [Fact]
    public void Save_WhitescapeTournamentName_IsRejected()
    {
        TournamentSettings initial = CreateInitialSettings();
        FakeNotificationService notifications = new();
        SettingsViewModel viewModel = new(initial, notifications)
        {
            Name = "     ",
        };

        viewModel.SaveCommand.Execute(null);

        Assert.Contains(notifications.Errors, error => error.Contains("Názov turnaja"));
    }

    // Cancel and dirty tracking

    [Fact]
    public void Cancel_RequestsCloseWithoutChangingTournament()
    {
        MainViewModel mainViewModel = CreateTestMainViewModel(new NoOpTournamentFileService());
        Tournament tournament = mainViewModel.Tournament;
        SettingsViewModel viewModel = new(tournament, new FakeNotificationService())
        {
            Name = "Unsaved name",
            NumberOfRounds = "9",
        };

        int closeRequests = 0;
        viewModel.CloseRequested += OnCloseRequested;

        viewModel.CancelCommand.Execute(null);

        Assert.Equal("Turnaj", tournament.Name);
        Assert.Equal(5, tournament.NumberOfRounds);
        Assert.Equal(1, closeRequests);

        viewModel.CloseRequested -= OnCloseRequested;

        void OnCloseRequested(object? sender, EventArgs e) => closeRequests++;
    }

    [Fact]
    public void Save_IsDisabledUntilASettingChanges()
    {
        TournamentSettings initial = CreateInitialSettings();
        SettingsViewModel viewModel = new(initial, new FakeNotificationService());

        Assert.False(viewModel.IsDirty);
        Assert.False(viewModel.SaveCommand.CanExecute(null));

        viewModel.Name = "Changed";

        Assert.True(viewModel.IsDirty);
        Assert.True(viewModel.SaveCommand.CanExecute(null));
    }

    [Fact]
    public void Save_BecomesCleanWhenASettingIsReverted()
    {
        TournamentSettings initial = CreateInitialSettings();
        SettingsViewModel viewModel = new(initial, new FakeNotificationService())
        {
            Name = "Changed",
        };

        Assert.True(viewModel.IsDirty);

        viewModel.Name = "Turnaj";

        Assert.False(viewModel.IsDirty);
        Assert.False(viewModel.SaveCommand.CanExecute(null));
    }

    // Round normalization

    [Fact]
    public void Save_NumberOfRoundsAboveMaximum_NormalizesToTen()
    {
        MainViewModel mainViewModel = CreateTestMainViewModel(new NoOpTournamentFileService());
        FakeNotificationService notifications = new();
        SettingsViewModel viewModel = new(mainViewModel.Tournament, notifications)
        {
            NumberOfRounds = "11",
            HandicapReduction = "0",
            SuperGroupGap = "2",
            TopGroupBar = "29",
            BottomGroupBar = "0",
        };

        TournamentSettings? saved = null;
        viewModel.TryApplySettings = settings =>
        {
            saved = settings;
            return true;
        };

        viewModel.SaveCommand.Execute(null);

        Assert.NotNull(saved);
        Assert.Equal((sbyte)10, saved.NumberOfRounds);
        Assert.Contains("Maximálny počet kôl", notifications.Errors[0]);
    }

    [Fact]
    public void Save_NumberOfRoundsBelowMinimum_NormalizesToOne()
    {
        MainViewModel mainViewModel = CreateTestMainViewModel(new NoOpTournamentFileService());
        FakeNotificationService notifications = new();
        SettingsViewModel viewModel = new(mainViewModel.Tournament, notifications)
        {
            NumberOfRounds = "0",
            HandicapReduction = "0",
            SuperGroupGap = "2",
            TopGroupBar = "29",
            BottomGroupBar = "0",
        };

        TournamentSettings? saved = null;
        viewModel.TryApplySettings = settings =>
        {
            saved = settings;
            return true;
        };

        viewModel.SaveCommand.Execute(null);

        Assert.NotNull(saved);
        Assert.Equal((sbyte)1, saved.NumberOfRounds);
        Assert.Contains("Minimálny počet kôl", notifications.Errors[0]);
    }

    // Criteria handling

    [Fact]
    public void Save_DuplicateCriteria_IsAllowed()
    {
        TournamentSettings initial = CreateInitialSettings();
        FakeNotificationService notifications = new();
        TournamentSettings? saved = null;
        SettingsViewModel viewModel = new(initial, notifications)
        {
            C2 = CriteriaSettings.AllCriteriaDict[CriteriaType.MMS],
            TryApplySettings = settings =>
            {
                saved = settings;
                return true;
            },
        };

        viewModel.SaveCommand.Execute(null);

        Assert.Null(notifications.Errors.FirstOrDefault(error => error.Contains("jedinečné")));
        Assert.NotNull(saved);
        Assert.Same(saved.C1, saved.C2);
    }

    [Fact]
    public void Save_NullCriteria_ShowsErrorAndRemainsOpen()
    {
        TournamentSettings initial = CreateInitialSettings();
        FakeNotificationService notifications = new();
        SettingsViewModel viewModel = new(initial, notifications)
        {
            C1 = null!,
        };
        bool closed = false;
        viewModel.CloseRequested += (_, _) => closed = true;

        viewModel.SaveCommand.Execute(null);

        Assert.Single(notifications.Errors);
        Assert.True(viewModel.IsDirty);
        Assert.False(closed);
    }

    [Fact]
    public void Save_InvalidManualBar_ShowsDomainErrorWithoutApplying()
    {
        FakeNotificationService notifications = new();
        bool applied = false;
        SettingsViewModel viewModel = new(CreateInitialSettings(), notifications)
        {
            AutomaticTopGroupBar = false,
            TopGroupBar = "5",
            BottomGroupBar = "5",
            TryApplySettings = _ => { applied = true; return true; }
        };

        viewModel.SaveCommand.Execute(null);

        Assert.False(applied);
        Assert.True(viewModel.IsDirty);
        Assert.Contains("Top group", Assert.Single(notifications.Errors));
    }

    [Fact]
    public void Save_NormalizesNameAndCriteriaBeforeCallbackAndCleanState()
    {
        Criteria known = CriteriaSettings.AllCriteriaDict[CriteriaType.SOS];
        TournamentSettings? saved = null;
        SettingsViewModel viewModel = new(CreateInitialSettings(), new FakeNotificationService())
        {
            Name = "  Cup  ",
            C1 = known with { },
            TryApplySettings = settings => { saved = settings; return true; }
        };

        viewModel.SaveCommand.Execute(null);

        Assert.NotNull(saved);
        Assert.Equal("Cup", saved.Name);
        Assert.Same(known, saved.C1);
        Assert.Equal("Cup", viewModel.Name);
        Assert.Equal(known, viewModel.C1);
        Assert.False(viewModel.IsDirty);
        viewModel.Name = "Other";
        Assert.True(viewModel.IsDirty);
        viewModel.Name = "Cup";
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public void Save_UnknownPairingLabel_ShowsErrorInsteadOfThrowing()
    {
        FakeNotificationService notifications = new();
        SettingsViewModel viewModel = new(CreateInitialSettings(), notifications)
        {
            SelectedPairingMethod = "unknown"
        };

        viewModel.SaveCommand.Execute(null);

        Assert.Single(notifications.Errors);
        Assert.True(viewModel.IsDirty);
    }

    // Helpers and fakes

    private static MainViewModel CreateTestMainViewModel(NoOpTournamentFileService fileService)
    {
        TestDialogService dialogService = new();
        TestNotificationService notificationService = new();
        TournamentState state = new(new Tournament(5));
        IPairingService pairingService = new PairingService();

        return new MainViewModel(
            new TournamentExportService(notificationService),
            new PersistenceViewModel(
                fileService,
                new FakeFileDialogService(),
                state,
                notificationService,
                new CriteriaCalculator()),
            state,
            new InlineUiDispatcher(),
            pairingService,
            dialogService,
            notificationService,
            new TestEgdSelectionDialogService(),
            new TestEgdService(),
            new CriteriaCalculator());
    }

    private static TournamentSettings CreateInitialSettings() => new(
        "Turnaj",
        5,
        2,
        true,
        true,
        2m,
        29m,
        0m,
        true,
        true,
        PairingMethod.Cross,
        PairingMethod.Random,
        PairingMethod.Weakest,
        CriteriaSettings.AllCriteriaDict[CriteriaType.MMS],
        CriteriaSettings.AllCriteriaDict[CriteriaType.SDS],
        CriteriaSettings.AllCriteriaDict[CriteriaType.SOS],
        CriteriaSettings.AllCriteriaDict[CriteriaType.VZP],
        CriteriaSettings.AllCriteriaDict[CriteriaType.NUL]);

    private sealed class NoOpTournamentFileService : ITournamentFileService
    {
        public Task<Tournament> LoadTournamentAsync(
            string path,
            IProgress<int>? progress,
            CancellationToken cancellation) => Task.FromResult<Tournament>(new(5));

        public Task<TournamentJsonSnapshot> SaveTournamentAsync(
            Tournament tournament,
            string path,
            IProgress<int>? progress,
            CancellationToken cancellation)
            => Task.FromResult(TournamentPersistence.CreateSnapshot(tournament));
    }

    private sealed class FakeNotificationService : INotificationService
    {
        public List<string> Errors { get; } = [];

        public void ShowError(string message, string title = "Chyba") => Errors.Add(message);

        public void ShowWarning(string message, string title = "Upozornenie") => Errors.Add(message);

        public void ShowMessage(string message, string title) { }

        public bool Confirm(string message, string title) => true;
    }
}
