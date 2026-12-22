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
using GoCarlos.NET.Models.Validators;
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.ViewModels.Records;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;

namespace GoCarlos.NET.ViewModels;

/// <summary>
/// Edits tournament settings and converts the form values into a validated <see cref="TournamentSettings"/>.
/// </summary>
/// <remarks>
/// Properties are initialized from an existing tournament or settings snapshot. <see cref="IsDirty"/> becomes
/// true only while a property differs from that snapshot. Save only builds and applies settings after validation.
/// </remarks>
public partial class SettingsViewModel : ObservableObject
{
    private const string Cross = "Hrable";
    private const string Strongest = "Najsilnejší súper";
    private const string Weakest = "Najslabší súper";
    private const string Random = "Náhodný súper";

    private readonly INotificationService _notificationService;
    private TournamentSettings _initialSettings;
    private bool _trackChanges;

    /// <summary>
    /// Initializes an editing view model from a tournament.
    /// </summary>
    /// <param name="tournament">The tournament whose settings are copied into the form.</param>
    /// <param name="notificationService">The service used to show validation and warning messages.</param>
    /// <exception cref="ArgumentNullException"><paramref name="notificationService"/> is <see langword="null"/>.</exception>
    public SettingsViewModel(Tournament tournament, INotificationService notificationService)
        : this(TournamentSettings.FromTournament(tournament), notificationService)
    {
    }

    /// <summary>
    /// Initializes an editing view model from a settings snapshot.
    /// </summary>
    /// <param name="initialSettings">The initial values used to detect changes.</param>
    /// <param name="notificationService">The service used to show validation and warning messages.</param>
    /// <exception cref="ArgumentNullException"><paramref name="notificationService"/> is <see langword="null"/>.</exception>
    public SettingsViewModel(TournamentSettings initialSettings, INotificationService notificationService)
    {
        _notificationService = notificationService;
        _initialSettings = initialSettings;
        _trackChanges = false;
        InitializePropertyValues(initialSettings);
        IsDirty = false;
        _trackChanges = true;
    }

    /// <summary>Gets or sets whether any editable property differs from the clean snapshot.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsDirty { get; set; }

    /// <summary>
    /// Callback that tries to apply a successfully built settings snapshot.
    /// </summary>
    /// <remarks>Return <see langword="true"/> to accept the settings and close; <see langword="false"/> keeps the window open.</remarks>
    public Func<TournamentSettings, bool>? TryApplySettings { get; set; }

    /// <summary>Occurs after cancel or after settings are accepted and marked clean.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>Gets or sets the complete list of available tournament criteria.</summary>
    [ObservableProperty]
    public partial Criteria[] AllCriteria { get; set; } = CriteriaSettings.AllCriteria;

    /// <summary>Gets or sets the primary ranking criterion.</summary>
    [ObservableProperty]
    public partial Criteria C1 { get; set; } = null!;

    /// <summary>Gets or sets the second ranking criterion.</summary>
    [ObservableProperty]
    public partial Criteria C2 { get; set; } = null!;

    /// <summary>Gets or sets the third ranking criterion.</summary>
    [ObservableProperty]
    public partial Criteria C3 { get; set; } = null!;

    /// <summary>Gets or sets the fourth ranking criterion.</summary>
    [ObservableProperty]
    public partial Criteria C4 { get; set; } = null!;

    /// <summary>Gets or sets the fifth ranking criterion.</summary>
    [ObservableProperty]
    public partial Criteria C5 { get; set; } = null!;

    /// <summary>Gets or sets the localized top-group pairing method.</summary>
    [ObservableProperty]
    public partial string SelectedTopGroupPairingMethod { get; set; } = string.Empty;

    /// <summary>Gets or sets the localized normal pairing method.</summary>
    [ObservableProperty]
    public partial string SelectedPairingMethod { get; set; } = string.Empty;

    /// <summary>Gets or sets the localized additional-pairing method.</summary>
    [ObservableProperty]
    public partial string SelectedAdditionMethod { get; set; } = string.Empty;

    /// <summary>Gets or sets the tournament name.</summary>
    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the round count as text for culture-independent parsing.</summary>
    [ObservableProperty]
    public partial string NumberOfRounds { get; set; } = string.Empty;

    /// <summary>Gets or sets the handicap reduction as text.</summary>
    [ObservableProperty]
    public partial string HandicapReduction { get; set; } = string.Empty;

    /// <summary>Gets or sets whether handicap is limited to nine stones.</summary>
    [ObservableProperty]
    public partial bool HandicapMaxNine { get; set; }

    /// <summary>Gets or sets whether the top-group boundary is calculated automatically.</summary>
    [ObservableProperty]
    public partial bool AutomaticTopGroupBar { get; set; }

    /// <summary>Gets or sets the super-group gap as text.</summary>
    [ObservableProperty]
    public partial string SuperGroupGap { get; set; } = string.Empty;

    /// <summary>Gets or sets the top-group boundary as text.</summary>
    [ObservableProperty]
    public partial string TopGroupBar { get; set; } = string.Empty;

    /// <summary>Gets or sets the bottom-group boundary as text.</summary>
    [ObservableProperty]
    public partial string BottomGroupBar { get; set; } = string.Empty;

    /// <summary>Gets or sets whether players from the same city should avoid each other.</summary>
    [ObservableProperty]
    public partial bool AvoidSameCityPairing { get; set; }

    /// <summary>Gets or sets whether handicap is based on McMahon score instead of GoR.</summary>
    [ObservableProperty]
    public partial bool HandicapBasedMm { get; set; }

    /// <summary>Gets the localized top-group pairing choices.</summary>
    public ObservableCollection<string> TopGroupPairingMethodCollection { get; private set; } =
    [
        Cross,
        Strongest,
        Weakest,
        Random,
    ];

    /// <summary>Gets the localized normal pairing choices.</summary>
    public ObservableCollection<string> PairingMethodCollection { get; private set; } =
    [
        Strongest,
        Weakest,
        Random,
    ];

    /// <summary>Gets the localized additional-pairing choices.</summary>
    public ObservableCollection<string> AdditionCollection { get; private set; } =
    [
        Strongest,
        Weakest,
        Random,
    ];

    /// <summary>Copies settings values into observable form properties without leaving the form dirty.</summary>
    /// <param name="settings">The settings snapshot to display.</param>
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
        && C1 == _initialSettings.C1
        && C2 == _initialSettings.C2
        && C3 == _initialSettings.C3
        && C4 == _initialSettings.C4
        && C5 == _initialSettings.C5
        && SelectedTopGroupPairingMethod == GetPairingMethodName(_initialSettings.TopGroupPairingMethod)
        && SelectedPairingMethod == GetPairingMethodName(_initialSettings.PairingMethod)
        && SelectedAdditionMethod == GetPairingMethodName(_initialSettings.AdditionMethod);

    /// <summary>Requests that the settings window close without applying changes.</summary>
    [RelayCommand]
    private void Cancel()
    {
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Validates the form, builds a <see cref="TournamentSettings"/> and tries to apply it.
    /// </summary>
    /// <remarks>
    /// Validation errors are shown directly. A warning is shown after an otherwise successful callback.
    /// The snapshot is marked clean only after the callback accepts the settings.
    /// </remarks>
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
            _notificationService.ShowWarning(buildResult.Warning);

        MarkClean(settings);
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Stores a successful settings snapshot and disables change tracking temporarily while updating the form.</summary>
    /// <param name="settings">The settings to mark as the new clean baseline.</param>
    private void MarkClean(TournamentSettings settings)
    {
        _trackChanges = false;
        _initialSettings = settings;
        InitializePropertyValues(settings);
        IsDirty = false;
        _trackChanges = true;
    }

    /// <summary>Parses and builds tournament settings from the form.</summary>
    /// <returns>A build result containing settings, validation errors and an optional normalization warning.</returns>
    private SettingsBuildResult TryBuildSettings()
    {
        SettingsValidationResult validation = TryParseInputs();
        if (validation.Errors.Count > 0)
            return new SettingsBuildResult(null, validation.Errors, null);

        ParsedSettings parsed = validation.Parsed!;
        NormalizedRounds normalized = NormalizeNumberOfRounds(parsed.NumberOfRounds);
        try
        {
            TournamentSettings settings = SettingsValidator.Normalize(
                CreateTournamentSettings(normalized.NumberOfRounds, parsed));
            return new SettingsBuildResult(settings, [], normalized.Warning);
        }
        catch (ArgumentException ex)
        {
            return new SettingsBuildResult(null, [ex.Message], null);
        }
    }

    /// <summary>Parses every text field and collects all validation errors.</summary>
    /// <returns>The parsed values when valid, or <see langword="null"/> together with the validation errors.</returns>
    private SettingsValidationResult TryParseInputs()
    {
        List<string> validationErrors = [];

        bool roundsParsed = TryParseInteger(NumberOfRounds, out int numberOfRounds);
        if (!roundsParsed)
            validationErrors.Add("Nepodarilo sa nastaviť počet kôl!");

        bool handicapReductionParsed = TryParseInteger(HandicapReduction, out int handicapReduction)
            && handicapReduction >= 0;
        if (!handicapReductionParsed)
            validationErrors.Add("Redukcia hendikepu musí byť nezáporné celé číslo.");

        bool superGroupGapParsed = TryParseDecimal(SuperGroupGap, out decimal superGroupGap);
        if (!superGroupGapParsed)
            validationErrors.Add("Nepodarilo sa nastaviť odskok SuperGroup!");

        bool topGroupBarParsed = TryParseDecimal(TopGroupBar, out decimal topGroupBar);
        if (!topGroupBarParsed)
            validationErrors.Add("Nepodarilo sa nastaviť hranicu TopGroup!");

        bool bottomGroupBarParsed = TryParseDecimal(BottomGroupBar, out decimal bottomGroupBar);
        if (!bottomGroupBarParsed)
            validationErrors.Add("Nepodarilo sa nastaviť hranicu BottomGroup!");

        if (string.IsNullOrWhiteSpace(Name))
            validationErrors.Add("Názov turnaja nemôže byť prázdny.");

        ParsedSettings parsed = new(
            numberOfRounds,
            handicapReduction,
            superGroupGap,
            topGroupBar,
            bottomGroupBar);

        return new SettingsValidationResult(validationErrors.Count == 0 ? parsed : null, validationErrors);
    }

    /// <summary>Normalizes the round count to the supported range of 1 through 10.</summary>
    /// <param name="numberOfRounds">The parsed round count.</param>
    /// <returns>The normalized count and an optional warning.</returns>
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
