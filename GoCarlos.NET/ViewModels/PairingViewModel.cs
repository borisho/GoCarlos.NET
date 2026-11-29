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

namespace GoCarlos.NET.ViewModels;

public partial class PairingViewModel(Pairing pairing) : ObservableObject, IEquatable<PairingViewModel?>
{
    private const string BLACK_WON = "1-0";
    private const string WHITE_WON = "0-1";
    private const string BOTH_WON = "1-1";
    private const string BOTH_LOST = "0-0";
    private const string DRAW = "½-½";
    private const string NONE = "?-?";
    private const string MARK = "(!)";

    private readonly Pairing pairing = pairing;
    private string selectedResult = pairing.Result switch
    {
        Result.BLACK_WON => BLACK_WON,
        Result.WHITE_WON => WHITE_WON,
        Result.BOTH_WON => BOTH_WON,
        Result.BOTH_LOST => BOTH_LOST,
        Result.DRAW => DRAW,
        _ => NONE,
    };

    public event EventHandler? DeletePairingRequested;
    public ObservableCollection<string> ResultList { get; private set; } =
        [
            BLACK_WON,
            WHITE_WON,
            BOTH_WON,
            BOTH_LOST,
            DRAW,
            NONE,
        ];
    public string SelectedResult
    {
        get => selectedResult;
        set
        {
            selectedResult = value;
            RefereeDecision = false;
            switch (value)
            {
                case BLACK_WON:
                    pairing.Result = Result.BLACK_WON;
                    break;
                case WHITE_WON:
                    pairing.Result = Result.WHITE_WON;
                    break;
                case BOTH_WON:
                    pairing.Result = Result.BOTH_WON;
                    RefereeDecision = true;
                    break;
                case BOTH_LOST:
                    pairing.Result = Result.BOTH_LOST;
                    RefereeDecision = true;
                    break;
                case DRAW:
                    pairing.Result = Result.DRAW;
                    break;
                case NONE:
                    pairing.Result = Result.NONE;
                    break;
                default: break;
            }

            OnPropertyChanged(nameof(SelectedResult));
            OnPropertyChanged(nameof(Results));
        }
    }
    public void SetResult(Result result)
    {
        RefereeDecision = false;
        switch (result)
        {
            case Result.BLACK_WON:
                pairing.Result = Result.BLACK_WON;
                SelectedResult = BLACK_WON;
                break;
            case Result.WHITE_WON:
                pairing.Result = Result.WHITE_WON;
                SelectedResult = WHITE_WON;
                break;
            case Result.BOTH_WON:
                pairing.Result = Result.BOTH_WON;
                SelectedResult = BOTH_WON;
                break;
            case Result.BOTH_LOST:
                pairing.Result = Result.BOTH_LOST;
                SelectedResult = BOTH_LOST;
                break;
            case Result.DRAW:
                pairing.Result = Result.DRAW;
                SelectedResult = DRAW;
                break;
            case Result.NONE:
                pairing.Result = Result.NONE;
                SelectedResult = NONE;
                break;
            default: break;
        }
    }
    public Pairing Pairing { get => pairing; }
    public int Board { get => pairing.BoardNumber; }
    public string Black
    {
        get
        {
            if (pairing.Black.Group == Group.Bye)
            {
                return "BYE";
            }

            return pairing.Black.Data.Last_Name + ", " + pairing.Black.Data.Name + " (" + pairing.Black.Data.Grade + ")";
        }
    }
    public string White
    {
        get
        {
            if (pairing.White.Group == Group.Bye)
            {
                return "BYE";
            }

            return pairing.White.Data.Last_Name + ", " + pairing.White.Data.Name + " (" + pairing.White.Data.Grade + ")";
        }
    }
    public string Results
    {
        get
        {
            return pairing.Result switch
            {
                Result.NONE => NONE,
                Result.DRAW => pairing.ResultByReferee ? DRAW + MARK : DRAW,
                Result.BOTH_LOST => BOTH_LOST + MARK,
                Result.BOTH_WON => BOTH_WON + MARK,
                Result.BLACK_WON => pairing.ResultByReferee ? BLACK_WON + MARK : BLACK_WON,
                Result.WHITE_WON => pairing.ResultByReferee ? WHITE_WON + MARK : WHITE_WON,
                _ => NONE,
            };
        }
    }
    public string Handicap
    {
        get => pairing.Handicap.ToString();
        set
        {
            if (int.TryParse(value, out int handicap) && handicap >= 0)
            {
                pairing.Handicap = handicap;
            }
            else
            {
                pairing.Handicap = 0;
            }

            OnPropertyChanged(nameof(Handicap));
        }
    }
    public bool RefereeDecision
    {
        get => pairing.ResultByReferee;
        set
        {
            pairing.ResultByReferee = value;
            OnPropertyChanged(nameof(RefereeDecision));
            OnPropertyChanged(nameof(Results));
        }
    }

    [RelayCommand]
    private void SwapColors()
    {
        sbyte roundNumber = pairing.RoundNumber;

        Player black = pairing.Black;
        Player white = pairing.White;

        white.ColorBalancer[roundNumber] = -1;
        black.ColorBalancer[roundNumber] = 1;

        pairing.Black = white;
        pairing.White = black;

        if (pairing.Result.Equals(Result.BLACK_WON))
        {
            pairing.Result = Result.WHITE_WON;
        }
        else if (pairing.Result.Equals(Result.WHITE_WON))
        {
            pairing.Result = Result.BLACK_WON;
        }

        selectedResult = pairing.Result switch
        {
            Result.BLACK_WON => BLACK_WON,
            Result.WHITE_WON => WHITE_WON,
            _ => selectedResult,
        };

        OnPropertyChanged(nameof(Board));
        OnPropertyChanged(nameof(SelectedResult));
        OnPropertyChanged(nameof(Black));
        OnPropertyChanged(nameof(White));
        OnPropertyChanged(nameof(Results));
        OnPropertyChanged(nameof(Handicap));
    }

    [RelayCommand]
    private void DeletePairing(ICloseable? window)
    {
        if (window is not null)
        {
            DeletePairingRequested?.Invoke(this, EventArgs.Empty);
            window?.Close();
        }
    }

    public override bool Equals(object? obj)
    {
        return obj is PairingViewModel pvm &&
            EqualityComparer<Pairing>.Default.Equals(pairing, pvm.pairing);
    }
    public bool Equals(PairingViewModel? other)
    {
        return other is not null &&
            EqualityComparer<Pairing>.Default.Equals(pairing, other.pairing);
    }
    public override int GetHashCode()
    {
        return base.GetHashCode();
    }
    public static bool operator ==(PairingViewModel? left, PairingViewModel? right)
    {
        return EqualityComparer<PairingViewModel>.Default.Equals(left, right);
    }
    public static bool operator !=(PairingViewModel? left, PairingViewModel? right)
    {
        return !(left == right);
    }
}
