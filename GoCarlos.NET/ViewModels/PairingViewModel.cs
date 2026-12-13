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
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GoCarlos.NET.ViewModels;

/// <summary>
/// View model for one <see cref="Models.Pairing"/>, used in the pairing list and in the pairing window.
/// </summary>
/// <remarks>
/// Changes are written directly to the wrapped pairing. Results are shown as texts such as <c>1-0</c> or <c>½-½</c>;
/// <c>(!)</c> is appended when a referee decided the result.
/// Two instances are equal when they wrap the same pairing.
/// </remarks>
/// <param name="pairing">The pairing to show and edit.</param>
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


    /// <summary>
    /// Occurs when the user asks to delete this pairing. The pairing list handles it by removing the pairing from the round.
    /// </summary>
    public event EventHandler? DeletePairingRequested;

    /// <summary>Gets the wrapped pairing.</summary>
    public Pairing Pairing => _pairing;

    /// <summary>Gets the board number.</summary>
    public int Board => _pairing.BoardNumber;

    /// <summary>
    /// Gets the black player as <c>Last name, First name (grade)</c>, or <c>BYE</c>.
    /// </summary>
    public string Black => DisplayName(_pairing.Black);

    /// <summary>
    /// Gets the white player as <c>Last name, First name (grade)</c>, or <c>BYE</c>.
    /// </summary>
    public string White => DisplayName(_pairing.White);

    /// <summary>Gets a value indicating whether either player is the BYE player.</summary>
    public bool IsByePairing => _pairing.Black.Group == Group.Bye || _pairing.White.Group == Group.Bye;

    /// <summary>Gets or sets the handicap as text.</summary>
    /// <remarks>A value that is not a whole number of 0 or more is stored as 0.</remarks>
    public string Handicap
    {
        get => _pairing.Handicap.ToString();
        set
        {
            _pairing.Handicap = int.TryParse(value, out int handicap) && handicap >= 0 ? handicap : 0;
            OnPropertyChanged();
        }
    }

    /// <summary>Gets the result texts the user can choose from in the pairing window.</summary>
    public ObservableCollection<string> ResultList { get; } =
        [BLACK_WON, WHITE_WON, BOTH_WON, BOTH_LOST, DRAW, NONE];

    /// <summary>
    /// Gets or sets the result text selected in the pairing window, without the referee mark.
    /// </summary>
    /// <remarks>
    /// The value is read from the pairing, so it is always up to date.
    /// Setting a different result works like <see cref="SetResult"/>: the referee flag is set for <c>1-1</c> and
    /// <c>0-0</c> and cleared otherwise. Setting the current result, an unknown text or <see langword="null"/>
    /// does nothing, so the referee flag is kept.
    /// </remarks>
    public string SelectedResult
    {
        get => ToText(_pairing.Result) ?? NONE;
        set
        {
            if (ToResult(value) is not Result result || result == _pairing.Result) return;
            SetResult(result);
        }
    }

    /// <summary>Gets or sets a value indicating whether a referee decided the result.</summary>
    public bool RefereeDecision
    {
        get => _pairing.ResultByReferee;
        set
        {
            _pairing.ResultByReferee = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Results));
        }
    }

    /// <summary>
    /// Gets the result text shown in the pairing list, for example <c>1-0</c>, <c>1-0(!)</c> or <c>?-?</c>.
    /// </summary>
    /// <remarks>
    /// <c>(!)</c> is added when a referee decided the result, and always for <c>1-1</c> and <c>0-0</c>.
    /// The pairing list uses these exact texts to colour the rows.
    /// </remarks>
    public string Results
    {
        get
        {
            Result result = _pairing.Result;
            string? text = ToText(result);
            if (text is null || result == Result.NONE) return NONE;

            bool marked = _pairing.ResultByReferee || result is Result.BOTH_WON or Result.BOTH_LOST;
            return marked ? text + MARK : text;
        }
    }

    /// <summary>
    /// Sets the pairing's result. The referee flag is set for <c>1-1</c> and <c>0-0</c> and cleared otherwise.
    /// </summary>
    /// <remarks>
    /// Used when the user clicks the result in the pairing list, and by <see cref="SelectedResult"/>.
    /// The flag is reset even when <paramref name="result"/> equals the current result. Unknown values are ignored.
    /// </remarks>
    /// <param name="result">The new result.</param>
    public void SetResult(Result result)
    {
        if (ToText(result) is null) return;

        _pairing.Result = result;
        _pairing.ResultByReferee = result is Result.BOTH_WON or Result.BOTH_LOST;

        OnPropertyChanged(nameof(SelectedResult));
        OnPropertyChanged(nameof(RefereeDecision));
        OnPropertyChanged(nameof(Results));
    }

    /// <summary>
    /// Swaps black and white, updates both players' colour balance for this round,
    /// and swaps the winner so the same player keeps the win.
    /// </summary>
    /// <remarks>
    /// Does nothing for a BYE pairing: the BYE player must stay white, because adding and removing
    /// pairings in <see cref="Round"/> rely on that.
    /// </remarks>
    [RelayCommand(CanExecute = nameof(CanSwapColors))]
    private void SwapColors()
    {
        if (!CanSwapColors()) return;

        Player black = _pairing.Black;
        Player white = _pairing.White;

        white.ColorBalancer[_pairing.RoundNumber] = -1;
        black.ColorBalancer[_pairing.RoundNumber] = 1;

        _pairing.Black = white;
        _pairing.White = black;

        if (_pairing.Result == Result.BLACK_WON) _pairing.Result = Result.WHITE_WON;
        else if (_pairing.Result == Result.WHITE_WON) _pairing.Result = Result.BLACK_WON;


        OnPropertyChanged(nameof(Board));
        OnPropertyChanged(nameof(Black));
        OnPropertyChanged(nameof(White));
        OnPropertyChanged(nameof(Handicap));
        OnPropertyChanged(nameof(SelectedResult));
        OnPropertyChanged(nameof(Results));
    }

    /// <summary>Determines whether <see cref="SwapColorsCommand"/> can run.</summary>
    /// <returns><see langword="true"/> unless this is a BYE pairing.</returns>
    private bool CanSwapColors() => !IsByePairing;

    /// <summary>
    /// Asks for this pairing to be deleted by raising <see cref="DeletePairingRequested"/>.
    /// </summary>
    [RelayCommand]
    private void DeletePairing() => DeletePairingRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Formats a player for display.</summary>
    /// <param name="player">The player to format.</param>
    /// <returns>
    /// <c>BYE</c> for the BYE player; otherwise <c>Last name, First name (grade)</c>.
    /// </returns>
    private static string DisplayName(Player player) => player.Group == Group.Bye
        ? "BYE"
        : $"{player.Data.Last_Name}, {player.Data.Name} ({player.Data.Grade})";

    /// <summary>Converts a result to its display text, without the referee mark.</summary>
    /// <param name="result">The result to convert.</param>
    /// <returns>The text, or <see langword="null"/> for an unknown value.</returns>
    private static string? ToText(Result result) => result switch
    {
        Result.BLACK_WON => BLACK_WON,
        Result.WHITE_WON => WHITE_WON,
        Result.BOTH_WON => BOTH_WON,
        Result.BOTH_LOST => BOTH_LOST,
        Result.DRAW => DRAW,
        Result.NONE => NONE,
        _ => null,
    };

    /// <summary>Converts a display text back to a result.</summary>
    /// <param name="text">The text without the referee mark.</param>
    /// <returns>
    /// The result, or <see langword="null"/> if the text is not known.
    /// </returns>
    private static Result? ToResult(string text) => text switch
    {
        BLACK_WON => Result.BLACK_WON,
        WHITE_WON => Result.WHITE_WON,
        BOTH_WON => Result.BOTH_WON,
        BOTH_LOST => Result.BOTH_LOST,
        DRAW => Result.DRAW,
        NONE => Result.NONE,
        _ => null,
    };

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as PairingViewModel);

    /// <summary>Determines whether <paramref name="other"/> wraps the same pairing.</summary>
    /// <param name="other">The view model to compare with.</param>
    /// <returns>
    /// <see langword="true"/> if both wrap the same pairing; otherwise <see langword="false"/>.
    /// </returns>
    public bool Equals(PairingViewModel? other) => other is not null
        && EqualityComparer<Pairing>.Default.Equals(_pairing, other._pairing);

    /// <inheritdoc/>
    public override int GetHashCode() => _pairing.GetHashCode();

    /// <summary>Determines whether two view models wrap the same pairing.</summary>
    public static bool operator ==(PairingViewModel? left, PairingViewModel? right) =>
        ReferenceEquals(left, right) || left is not null && left.Equals(right);

    /// <summary>Determines whether two view models wrap different pairings.</summary>
    public static bool operator !=(PairingViewModel? left, PairingViewModel? right) => !(left == right);
}