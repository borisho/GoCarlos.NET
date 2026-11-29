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
using GoCarlos.NET.Interfaces;
using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Enums;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows;

namespace GoCarlos.NET.ViewModels;

public partial class SettingsViewModel(MainViewModel mvm) : ObservableObject
{
    private const string Cross = "Hrable";
    private const string Adjacent = "Najsilnejší súper";
    private const string Weakest = "Najslabší súper";
    private const string Random = "Náhodný súper";

    private readonly Action<string> showValidationError = message => MessageBox.Show(
        message,
        "Chyba",
        MessageBoxButton.OK,
        MessageBoxImage.Error);

    public readonly MainViewModel mvm = mvm;

    internal SettingsViewModel(MainViewModel mvm, Action<string> showValidationError)
        : this(mvm)
    {
        this.showValidationError = showValidationError;
    }

    [ObservableProperty]
    public partial Criteria[] AllCriteria { get; set; } = CriteriaSettings.AllCriteria;

    [ObservableProperty]
    public partial Criteria C1 { get; set; } = mvm.Tournament.CriteriaSettings.Criterias[0];

    [ObservableProperty]
    public partial Criteria C2 { get; set; } = mvm.Tournament.CriteriaSettings.Criterias[1];

    [ObservableProperty]
    public partial Criteria C3 { get; set; } = mvm.Tournament.CriteriaSettings.Criterias[2];

    [ObservableProperty]
    public partial Criteria C4 { get; set; } = mvm.Tournament.CriteriaSettings.Criterias[3];

    [ObservableProperty]
    public partial Criteria C5 { get; set; } = mvm.Tournament.CriteriaSettings.Criterias[4];

    [ObservableProperty]
    public partial string SelectedTopGroupPairingMethod { get; set; } = mvm.Tournament.TopGroupPairingMethod switch
    {
        PairingMethod.Cross => Cross,
        PairingMethod.Strongest => Adjacent,
        PairingMethod.Weakest => Weakest,
        _ => Random,
    };
    [ObservableProperty]
    public partial string SelectedPairingMethod { get; set; } = mvm.Tournament.PairingMethod switch
    {
        PairingMethod.Strongest => Adjacent,
        PairingMethod.Weakest => Weakest,
        _ => Random,
    };

    [ObservableProperty]
    public partial string SelectedGroupAdditionMethod { get; set; } = mvm.Tournament.AdditionMethod switch
    {
        PairingMethod.Strongest => Adjacent,
        PairingMethod.Random => Random,
        _ => Weakest,
    };

    [ObservableProperty]
    public partial string Name { get; set; } = mvm.Tournament.Name;

    [ObservableProperty]
    public partial string NumberOfRounds { get; set; } = mvm.Tournament.NumberOfRounds.ToString();

    [ObservableProperty]
    public partial string HandicapReduction { get; set; } = mvm.Tournament.HandicapReduction.ToString();

    [ObservableProperty]
    public partial bool HandicapMaxNine { get; set; } = mvm.Tournament.HandicapMaxNine;

    [ObservableProperty]
    public partial bool AutomaticTopGroupBar { get; set; } = mvm.Tournament.AutomaticTopGroupBar;

    [ObservableProperty]
    public partial string SuperGroupGap { get; set; } = mvm.Tournament.SuperGroupGap.ToString();

    [ObservableProperty]
    public partial string TopGroupBar { get; set; } = mvm.Tournament.TopGroupBar.ToString();

    [ObservableProperty]
    public partial string BottomGroupBar { get; set; } = mvm.Tournament.BottomGroupBar.ToString();

    [ObservableProperty]
    public partial bool AvoidSameCityPairing { get; set; } = mvm.Tournament.AvoidSameCityPairing;

    [ObservableProperty]
    public partial bool HandicapBasedMm { get; set; } = mvm.Tournament.HandicapBasedMm;

    public ObservableCollection<string> TopGroupPairingMethodCollection { get; private set; } =
        [
            Cross,
            Adjacent,
            Weakest,
            Random,
        ];
    public ObservableCollection<string> PairingMethodCollection { get; private set; } =
        [
            Adjacent,
            Weakest,
            Random,
        ];
    public ObservableCollection<string> GroupAdditionCollection { get; private set; } =
        [
            Adjacent,
            Weakest,
            Random,
        ];

    [RelayCommand]
    private void SaveAndExit(ICloseable? window)
    {
        if (window is null) return;

        List<string> validationErrors = [];
        bool roundsParsed = int.TryParse(NumberOfRounds, out int numberOfRounds);
        if (!roundsParsed)
        {
            validationErrors.Add("Nepodarilo sa nastaviť počet kôl!");
        }

        bool handicapReductionParsed = int.TryParse(HandicapReduction, out int handicapReduction)
            && handicapReduction >= 0;
        if (!handicapReductionParsed)
        {
            validationErrors.Add("Redukcia hendikepu musí byť nezáporné celé číslo.");
        }

        bool superGroupGapParsed = decimal.TryParse(SuperGroupGap, out decimal superGroupGap);
        if (!superGroupGapParsed)
        {
            validationErrors.Add("Nepodarilo sa nastaviť odskok SuperGroup!");
        }

        bool topGroupBarParsed = decimal.TryParse(TopGroupBar, out decimal topGroupBar);
        if (!topGroupBarParsed)
        {
            validationErrors.Add("Nepodarilo sa nastaviť hranicu TopGroup!");
        }

        bool bottomGroupBarParsed = decimal.TryParse(BottomGroupBar, out decimal bottomGroupBar);
        if (!bottomGroupBarParsed)
        {
            validationErrors.Add("Nepodarilo sa nastaviť hranicu BottomGroup!");
        }

        if (validationErrors.Count > 0)
        {
            showValidationError(string.Join(Environment.NewLine, validationErrors));
            return;
        }

        if (numberOfRounds > 10)
        {
            numberOfRounds = 10;
            MessageBox.Show("Maximálny počet kôl je 10, nastavujem 10!", "Upozornenie", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        else if (numberOfRounds < 1)
        {
            numberOfRounds = 1;
            MessageBox.Show("Minimálny počet kôl je 1, nastavujem 1!", "Upozornenie", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        mvm.Tournament.Name = Name;
        mvm.Tournament.AvoidSameCityPairing = AvoidSameCityPairing;
        mvm.Tournament.HandicapBasedMm = HandicapBasedMm;
        mvm.Tournament.HandicapMaxNine = HandicapMaxNine;
        mvm.Tournament.AutomaticTopGroupBar = AutomaticTopGroupBar;
        mvm.Tournament.HandicapReduction = handicapReduction;
        mvm.Tournament.SuperGroupGap = superGroupGap;
        mvm.Tournament.TopGroupBar = topGroupBar;
        mvm.Tournament.BottomGroupBar = bottomGroupBar;

        mvm.Tournament.TopGroupPairingMethod = SelectedTopGroupPairingMethod switch
        {
            Cross => PairingMethod.Cross,
            Adjacent => PairingMethod.Strongest,
            Weakest => PairingMethod.Weakest,
            _ => PairingMethod.Random,
        };

        mvm.Tournament.PairingMethod = SelectedPairingMethod switch
        {
            Adjacent => PairingMethod.Strongest,
            Weakest => PairingMethod.Weakest,
            _ => PairingMethod.Random,
        };

        mvm.Tournament.AdditionMethod = SelectedGroupAdditionMethod switch
        {
            Adjacent => PairingMethod.Strongest,
            Random => PairingMethod.Random,
            _ => PairingMethod.Weakest,
        };

        mvm.Tournament.NumberOfRounds = (sbyte)numberOfRounds;
        if (mvm.Tournament.CurrentRound > numberOfRounds - 1)
        {
            mvm.GoToAndRefreshRound((sbyte)(numberOfRounds - 1));
        }

        mvm.Tournament.CriteriaSettings.Criterias[0] = C1;
        mvm.Tournament.CriteriaSettings.Criterias[1] = C2;
        mvm.Tournament.CriteriaSettings.Criterias[2] = C3;
        mvm.Tournament.CriteriaSettings.Criterias[3] = C4;
        mvm.Tournament.CriteriaSettings.Criterias[4] = C5;

        window.Close();
    }
}
