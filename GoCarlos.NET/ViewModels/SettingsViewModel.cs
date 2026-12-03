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
using GoCarlos.NET.Services.Impl;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;

namespace GoCarlos.NET.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private const string Cross = "Hrable";
    private const string Strongest = "Najsilnejší súper";
    private const string Weakest = "Najslabší súper";
    private const string Random = "Náhodný súper";

    private readonly INotificationService _notificationService;
    private TournamentSettings _initialSettings;
    private bool _trackChanges;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsDirty { get; set; }

    public Func<TournamentSettings, bool>? TryApplySettings { get; set; }

    public event EventHandler? CloseRequested;

    [ObservableProperty]
    public partial Criteria[] AllCriteria { get; set; } = CriteriaSettings.AllCriteria;

    [ObservableProperty]
    public partial Criteria C1 { get; set; } = null!;

    [ObservableProperty]
    public partial Criteria C2 { get; set; } = null!;

    [ObservableProperty]
    public partial Criteria C3 { get; set; } = null!;

    [ObservableProperty]
    public partial Criteria C4 { get; set; } = null!;

    [ObservableProperty]
    public partial Criteria C5 { get; set; } = null!;

    [ObservableProperty]
    public partial string SelectedTopGroupPairingMethod { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectedPairingMethod { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectedAdditionMethod { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string NumberOfRounds { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string HandicapReduction { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HandicapMaxNine { get; set; }

    [ObservableProperty]
    public partial bool AutomaticTopGroupBar { get; set; }

    [ObservableProperty]
    public partial string SuperGroupGap { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string TopGroupBar { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string BottomGroupBar { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool AvoidSameCityPairing { get; set; }

    [ObservableProperty]
    public partial bool HandicapBasedMm { get; set; }

    public ObservableCollection<string> TopGroupPairingMethodCollection { get; private set; } =
        [
            Cross,
            Strongest,
            Weakest,
            Random,
        ];
    public ObservableCollection<string> PairingMethodCollection { get; private set; } =
        [
            Strongest,
            Weakest,
            Random,
        ];
    public ObservableCollection<string> AdditionCollection { get; private set; } =
        [
            Strongest,
            Weakest,
            Random,
        ];

    public SettingsViewModel(Tournament tournament, INotificationService notificationService)
        : this(TournamentSettings.FromTournament(tournament), notificationService)
    {
    }

    public SettingsViewModel(TournamentSettings initialSettings)
        : this(initialSettings, new WpfNotificationService())
    {
    }

    public SettingsViewModel(TournamentSettings initialSettings, INotificationService notificationService)
    {
        _notificationService = notificationService;
        _initialSettings = initialSettings;
        _trackChanges = false;
        InitializePropertyValues(initialSettings);
        IsDirty = false;
        _trackChanges = true;
    }

    private void InitializePropertyValues(TournamentSettings settings)
    {
        AllCriteria = CriteriaSettings.AllCriteria;
        C1 = settings.C1;
        C2 = settings.C2;
        C3 = settings.C3;
        C4 = settings.C4;
        C5 = settings.C5;
        SelectedTopGroupPairingMethod = settings.TopGroupPairingMethod switch
        {
            PairingMethod.Cross => Cross,
            PairingMethod.Strongest => Strongest,
            PairingMethod.Weakest => Weakest,
            _ => Random,
        };
        SelectedPairingMethod = settings.PairingMethod switch
        {
            PairingMethod.Strongest => Strongest,
            PairingMethod.Weakest => Weakest,
            _ => Random,
        };
        SelectedAdditionMethod = settings.AdditionMethod switch
        {
            PairingMethod.Strongest => Strongest,
            PairingMethod.Random => Random,
            _ => Weakest,
        };
        Name = settings.Name;
        NumberOfRounds = settings.NumberOfRounds.ToString(CultureInfo.InvariantCulture);
        HandicapReduction = settings.HandicapReduction.ToString(CultureInfo.InvariantCulture);
        HandicapMaxNine = settings.HandicapMaxNine;
        AutomaticTopGroupBar = settings.AutomaticTopGroupBar;
        SuperGroupGap = settings.SuperGroupGap.ToString(CultureInfo.CurrentCulture);
        TopGroupBar = settings.TopGroupBar.ToString(CultureInfo.CurrentCulture);
        BottomGroupBar = settings.BottomGroupBar.ToString(CultureInfo.CurrentCulture);
        AvoidSameCityPairing = settings.AvoidSameCityPairing;
        HandicapBasedMm = settings.HandicapBasedMm;
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        if (_trackChanges && e.PropertyName != nameof(IsDirty))
        {
            IsDirty = !HasInitialValues();
        }
    }

    private bool HasInitialValues() =>
        Name == _initialSettings.Name
        && NumberOfRounds == _initialSettings.NumberOfRounds.ToString(CultureInfo.InvariantCulture)
        && HandicapReduction == _initialSettings.HandicapReduction.ToString(CultureInfo.InvariantCulture)
        && HandicapMaxNine == _initialSettings.HandicapMaxNine
        && AutomaticTopGroupBar == _initialSettings.AutomaticTopGroupBar
        && SuperGroupGap == _initialSettings.SuperGroupGap.ToString(CultureInfo.CurrentCulture)
        && TopGroupBar == _initialSettings.TopGroupBar.ToString(CultureInfo.CurrentCulture)
        && BottomGroupBar == _initialSettings.BottomGroupBar.ToString(CultureInfo.CurrentCulture)
        && AvoidSameCityPairing == _initialSettings.AvoidSameCityPairing
        && HandicapBasedMm == _initialSettings.HandicapBasedMm
        && ReferenceEquals(C1, _initialSettings.C1)
        && ReferenceEquals(C2, _initialSettings.C2)
        && ReferenceEquals(C3, _initialSettings.C3)
        && ReferenceEquals(C4, _initialSettings.C4)
        && ReferenceEquals(C5, _initialSettings.C5)
        && SelectedTopGroupPairingMethod == GetPairingMethodName(_initialSettings.TopGroupPairingMethod)
        && SelectedPairingMethod == GetPairingMethodName(_initialSettings.PairingMethod)
        && SelectedAdditionMethod == GetPairingMethodName(_initialSettings.AdditionMethod);

    [RelayCommand]
    private void Cancel()
    {
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(IsDirty))]
    private void Save()
    {
        SettingsBuildResult buildResult = TryBuildSettings();

        if (buildResult.Errors.Count > 0)
        {
            _notificationService.ShowError(string.Join(Environment.NewLine, buildResult.Errors));
            return;
        }

        TournamentSettings settings = buildResult.Settings!;

        if (TryApplySettings is not null && !TryApplySettings(settings))
            return;

        if (buildResult.Warning is not null)
        {
            _notificationService.ShowWarning(buildResult.Warning);
        }

        MarkClean(settings);
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private void MarkClean(TournamentSettings settings)
    {
        _trackChanges = false;
        _initialSettings = settings;
        InitializePropertyValues(settings);
        IsDirty = false;
        _trackChanges = true;

    }

    private SettingsBuildResult TryBuildSettings()
    {
        SettingsValidationResult validation = TryParseInputs();
        if (validation.Errors.Count > 0)
        {
            return new SettingsBuildResult(null, validation.Errors, null);
        }

        ParsedSettings parsed = validation.Parsed!;
        NormalizedRounds normalized = NormalizeNumberOfRounds(parsed.NumberOfRounds);
        TournamentSettings settings = CreateTournamentSettings(normalized.NumberOfRounds, parsed);

        return new SettingsBuildResult(settings, [], normalized.Warning);
    }

    private SettingsValidationResult TryParseInputs()
    {
        List<string> validationErrors = [];

        bool roundsParsed = TryParseInteger(NumberOfRounds, out int numberOfRounds);
        if (!roundsParsed)
        {
            validationErrors.Add("Nepodarilo sa nastaviť počet kôl!");
        }

        bool handicapReductionParsed = TryParseInteger(HandicapReduction, out int handicapReduction)
            && handicapReduction >= 0;
        if (!handicapReductionParsed)
        {
            validationErrors.Add("Redukcia hendikepu musí byť nezáporné celé číslo.");
        }

        bool superGroupGapParsed = TryParseDecimal(SuperGroupGap, out decimal superGroupGap);
        if (!superGroupGapParsed)
        {
            validationErrors.Add("Nepodarilo sa nastaviť odskok SuperGroup!");
        }

        bool topGroupBarParsed = TryParseDecimal(TopGroupBar, out decimal topGroupBar);
        if (!topGroupBarParsed)
        {
            validationErrors.Add("Nepodarilo sa nastaviť hranicu TopGroup!");
        }

        bool bottomGroupBarParsed = TryParseDecimal(BottomGroupBar, out decimal bottomGroupBar);
        if (!bottomGroupBarParsed)
        {
            validationErrors.Add("Nepodarilo sa nastaviť hranicu BottomGroup!");
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            validationErrors.Add("Názov turnaja nemôže byť prázdny.");
        }

        ParsedSettings parsed = new(
            numberOfRounds,
            handicapReduction,
            superGroupGap,
            topGroupBar,
            bottomGroupBar);

        return new SettingsValidationResult(validationErrors.Count == 0 ? parsed : null, validationErrors);
    }

    private static NormalizedRounds NormalizeNumberOfRounds(int numberOfRounds)
    {
        if (numberOfRounds > 10)
            return new NormalizedRounds(10, "Maximálny počet kôl je 10, nastavujem 10!");

        if (numberOfRounds < 1)
            return new NormalizedRounds(1, "Minimálny počet kôl je 1, nastavujem 1!");

        return new NormalizedRounds((sbyte)numberOfRounds, null);
    }

    private TournamentSettings CreateTournamentSettings(sbyte numberOfRounds, ParsedSettings parsed)
    {
        ArgumentNullException.ThrowIfNull(C1);
        ArgumentNullException.ThrowIfNull(C2);
        ArgumentNullException.ThrowIfNull(C3);
        ArgumentNullException.ThrowIfNull(C4);
        ArgumentNullException.ThrowIfNull(C5);

        return new(Name, numberOfRounds, parsed.HandicapReduction, HandicapMaxNine,
            AutomaticTopGroupBar, parsed.SuperGroupGap, parsed.TopGroupBar, parsed.BottomGroupBar,
            AvoidSameCityPairing, HandicapBasedMm, GetPairingMethod(SelectedTopGroupPairingMethod),
            GetPairingMethod(SelectedPairingMethod), GetPairingMethod(SelectedAdditionMethod),
            C1, C2, C3, C4, C5);
    }

    private static string GetPairingMethodName(PairingMethod method) => method switch
    {
        PairingMethod.Cross => Cross,
        PairingMethod.Strongest => Strongest,
        PairingMethod.Weakest => Weakest,
        _ => Random,
    };

    private static PairingMethod GetPairingMethod(string name) => name switch
    {
        Cross => PairingMethod.Cross,
        Strongest => PairingMethod.Strongest,
        Weakest => PairingMethod.Weakest,
        Random => PairingMethod.Random,
        _ => throw new ArgumentException("Invalid state of PairingMethod", nameof(name))
    };

    private static bool TryParseDecimal(string text, out decimal value) =>
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out value)
        || decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value);

    private static bool TryParseInteger(string text, out int value) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out value)
        || int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
}
