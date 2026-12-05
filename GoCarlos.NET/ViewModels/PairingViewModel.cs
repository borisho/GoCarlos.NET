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

public sealed partial class PairingViewModel(Pairing pairing) : ObservableObject, IEquatable<PairingViewModel?>
{
    private const string BLACK_WON = "1-0";
    private const string WHITE_WON = "0-1";
    private const string BOTH_WON = "1-1";
    private const string BOTH_LOST = "0-0";
    private const string DRAW = "½-½";
    private const string NONE = "?-?";
    private const string MARK = "(!)";

    private readonly Pairing _pairing = pairing;
    private string _selectedResult = pairing.Result switch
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
        get => _selectedResult;
        set
        {
            _selectedResult = value;
            RefereeDecision = false;
            switch (value)
            {
                case BLACK_WON:
                    _pairing.Result = Result.BLACK_WON;
                    break;
                case WHITE_WON:
                    _pairing.Result = Result.WHITE_WON;
                    break;
                case BOTH_WON:
                    _pairing.Result = Result.BOTH_WON;
                    RefereeDecision = true;
                    break;
                case BOTH_LOST:
                    _pairing.Result = Result.BOTH_LOST;
                    RefereeDecision = true;
                    break;
                case DRAW:
                    _pairing.Result = Result.DRAW;
                    break;
                case NONE:
                    _pairing.Result = Result.NONE;
                    break;
                default: break;
            }

            OnPropertyChanged(nameof(SelectedResult));
            OnPropertyChanged(nameof(Results));
        }
    }
    public void SetResult(Result result)
    {
        string? newSelectedResult = result switch
        {
            Result.BLACK_WON => BLACK_WON,
            Result.WHITE_WON => WHITE_WON,
            Result.BOTH_WON => BOTH_WON,
            Result.BOTH_LOST => BOTH_LOST,
            Result.DRAW => DRAW,
            Result.NONE => NONE,
            _ => null
        };

        if (newSelectedResult is null) return;

        _pairing.Result = result;
        _pairing.ResultByReferee = result is Result.BOTH_WON or Result.BOTH_LOST;
        _selectedResult = newSelectedResult;

        OnPropertyChanged(nameof(SelectedResult));
        OnPropertyChanged(nameof(RefereeDecision));
        OnPropertyChanged(nameof(Results));
    }
    public Pairing Pairing { get => _pairing; }
    public int Board { get => _pairing.BoardNumber; }
    public string Black
    {
        get
        {
            if (_pairing.Black.Group == Group.Bye)
            {
                return "BYE";
            }

            return _pairing.Black.Data.Last_Name + ", " + _pairing.Black.Data.Name + " (" + _pairing.Black.Data.Grade + ")";
        }
    }
    public string White
    {
        get
        {
            if (_pairing.White.Group == Group.Bye)
            {
                return "BYE";
            }

            return _pairing.White.Data.Last_Name + ", " + _pairing.White.Data.Name + " (" + _pairing.White.Data.Grade + ")";
        }
    }
    public string Results
    {
        get
        {
            return _pairing.Result switch
            {
                Result.NONE => NONE,
                Result.DRAW => _pairing.ResultByReferee ? DRAW + MARK : DRAW,
                Result.BOTH_LOST => BOTH_LOST + MARK,
                Result.BOTH_WON => BOTH_WON + MARK,
                Result.BLACK_WON => _pairing.ResultByReferee ? BLACK_WON + MARK : BLACK_WON,
                Result.WHITE_WON => _pairing.ResultByReferee ? WHITE_WON + MARK : WHITE_WON,
                _ => NONE,
            };
        }
    }
    public string Handicap
    {
        get => _pairing.Handicap.ToString();
        set
        {
            if (int.TryParse(value, out int handicap) && handicap >= 0)
            {
                _pairing.Handicap = handicap;
            }
            else
            {
                _pairing.Handicap = 0;
            }

            OnPropertyChanged(nameof(Handicap));
        }
    }
    public bool RefereeDecision
    {
        get => _pairing.ResultByReferee;
        set
        {
            _pairing.ResultByReferee = value;
            OnPropertyChanged(nameof(RefereeDecision));
            OnPropertyChanged(nameof(Results));
        }
    }

    [RelayCommand]
    private void SwapColors()
    {
        sbyte roundNumber = _pairing.RoundNumber;

        Player black = _pairing.Black;
        Player white = _pairing.White;

        white.ColorBalancer[roundNumber] = -1;
        black.ColorBalancer[roundNumber] = 1;

        _pairing.Black = white;
        _pairing.White = black;

        if (_pairing.Result.Equals(Result.BLACK_WON))
        {
            _pairing.Result = Result.WHITE_WON;
        }
        else if (_pairing.Result.Equals(Result.WHITE_WON))
        {
            _pairing.Result = Result.BLACK_WON;
        }

        _selectedResult = _pairing.Result switch
        {
            Result.BLACK_WON => BLACK_WON,
            Result.WHITE_WON => WHITE_WON,
            _ => _selectedResult,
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

    public override bool Equals(object? obj) => Equals(obj as PairingViewModel);
    public bool Equals(PairingViewModel? other) => other is not null
        && EqualityComparer<Pairing>.Default.Equals(_pairing, other._pairing);
    public override int GetHashCode() => _pairing.GetHashCode();
    public static bool operator ==(PairingViewModel? left, PairingViewModel? right) => ReferenceEquals(left, right)
        || left is not null && left.Equals(right);
    public static bool operator !=(PairingViewModel? left, PairingViewModel? right) => !(left == right);
}
