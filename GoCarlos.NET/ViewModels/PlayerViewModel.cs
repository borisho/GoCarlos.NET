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
using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Egd;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.Services.Impl;
using System;
using System.Collections.Generic;

namespace GoCarlos.NET.ViewModels;

/// <summary>
/// Bindable view model for one player in a tournament.
/// </summary>
/// <remarks>
/// It wraps a <see cref="Player"/> and the shared <see cref="ITournamentState"/>. Calculated
/// standings and round values are read through this view model and refresh automatically when
/// <see cref="CurrentRound"/> changes.
/// </remarks>
public sealed partial class PlayerViewModel : ObservableObject, IEquatable<PlayerViewModel?>
{
    private readonly ITournamentState _tournamentState;
    private readonly Player _player;

    /// <summary>
    /// Initializes a view model with a private tournament state for the supplied tournament.
    /// </summary>
    /// <param name="tournament">The tournament that owns the player.</param>
    /// <param name="player">The player to wrap.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="tournament"/> or <paramref name="player"/> is <see langword="null"/>.
    /// </exception>
    public PlayerViewModel(Tournament tournament, Player player)
        : this(new TournamentState(tournament), player)
    {
    }

    /// <summary>
    /// Initializes a view model that shares an existing tournament state.
    /// </summary>
    /// <param name="tournamentState">The state that owns the tournament.</param>
    /// <param name="player">The player to wrap.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="tournamentState"/> or <paramref name="player"/> is <see langword="null"/>.
    /// </exception>
    public PlayerViewModel(ITournamentState tournamentState, Player player)
    {
        ArgumentNullException.ThrowIfNull(tournamentState);
        ArgumentNullException.ThrowIfNull(player);

        _tournamentState = tournamentState;
        _player = player;
        CurrentRound = _tournamentState.Tournament.CurrentRound;
    }

    /// <summary>Gets the tournament state used for current-round and criteria calculations.</summary>
    public ITournamentState TournamentState => _tournamentState;

    /// <summary>Gets or sets the round currently displayed for this player.</summary>
    /// <remarks>Changing this value refreshes all calculated properties.</remarks>
    [ObservableProperty]
    public partial sbyte CurrentRound { get; set; }

    partial void OnCurrentRoundChanged(sbyte value)
    {
        Refresh();
    }

    /// <summary>Gets the wrapped model player.</summary>
    internal Player Player => _player;

    /// <summary>Gets the player's current tournament place.</summary>
    public int Place => _player.Place;

    /// <summary>Gets the player's display name.</summary>
    public string FullName => _player.FullName;

    /// <summary>Gets the player's country code.</summary>
    public string State => _player.Data.Country_Code;

    /// <summary>Gets the player's club name.</summary>
    public string Club => _player.Data.Club;

    /// <summary>Gets the player's Go grade.</summary>
    public string Grade => _player.Grade;

    /// <summary>Gets the player's numeric Go rating.</summary>
    public int Gor => _player.Rating;

    /// <summary>Gets whether the player shares a place with another player.</summary>
    public bool SharedPlace => _player.SharedPlace;

    /// <summary>Gets or sets the player's tournament group color.</summary>
    /// <remarks>Assigning the same value does not raise a property-changed notification.</remarks>
    public Group GroupColor
    {
        get => _player.Group;
        set
        {
            if (_player.Group == value)
                return;

            _player.Group = value;
            OnPropertyChanged(nameof(GroupColor));
        }
    }

    /// <summary>Determines whether the player is scheduled to play in <paramref name="roundNumber"/>.</summary>
    /// <param name="roundNumber">The zero-based round index.</param>
    /// <returns><see langword="true"/> if the player plays in the round; otherwise <see langword="false"/>.</returns>
    internal bool IsPlayingRound(sbyte roundNumber)
        => _player.RoundsPlaying.Contains(roundNumber);

    /// <summary>Raises a change notification for every binding property on this view model.</summary>
    internal void Refresh()
        => OnPropertyChanged(string.Empty);

    /// <summary>
    /// Copies edited player data and round participation into the wrapped player, then refreshes the view model.
    /// </summary>
    /// <param name="editedPlayer">The player containing the new values.</param>
    /// <param name="tournament">The tournament whose rounds will be updated.</param>
    /// <exception cref="ArgumentNullException">
    /// An argument or <see cref="Player.Data"/> on <paramref name="editedPlayer"/> is <see langword="null"/>.
    /// </exception>
    internal void ApplyEdit(Player editedPlayer, Tournament tournament)
    {
        ArgumentNullException.ThrowIfNull(editedPlayer);
        ArgumentNullException.ThrowIfNull(editedPlayer.Data);
        ArgumentNullException.ThrowIfNull(tournament);

        _player.Data = new EGD_Data(editedPlayer.Data);
        _player.Grade = editedPlayer.Grade;
        _player.Rating = editedPlayer.Rating;
        _player.Group = editedPlayer.Group;

        _player.RoundsPlaying.Clear();
        foreach (sbyte roundNumber in editedPlayer.RoundsPlaying)
            _player.RoundsPlaying.Add(roundNumber);

        tournament.UpdatePlayerPlayingRounds(_player);

        Refresh();
    }

    /// <summary>
    /// Gets the number of rounds in which the player played white up to <see cref="CurrentRound"/>.
    /// </summary>
    /// <remarks>It excludes the current round when <see cref="Tournament.CountCurrentRound"/> is false.</remarks>
    public int NrW
    {
        get
        {
            sbyte roundNumber = CurrentRound;

            if (!_tournamentState.Tournament.CountCurrentRound)
                roundNumber--;

            return _player.CalculateTotalPlayedWhite(roundNumber);
        }
    }

    /// <summary>
    /// Gets the summed pairing balance up to <see cref="CurrentRound"/>.
    /// </summary>
    /// <remarks>It excludes the current round when <see cref="Tournament.CountCurrentRound"/> is false.</remarks>
    public int PairingBalancer
    {
        get
        {
            sbyte roundNumber = CurrentRound;

            if (!_tournamentState.Tournament.CountCurrentRound)
                roundNumber--;

            return _player.CalculatePairingBalancer(roundNumber);
        }
    }

    /// <summary>Gets the player's McMahon points.</summary>
    public decimal Points => _player.Points;

    /// <summary>Gets the player's score-keeper score.</summary>
    public decimal Score => _player.Score;

    /// <summary>Gets the player's extended score used by pair-balancing criteria.</summary>
    public decimal ScoreX => _player.ScoreX;

    /// <summary>Gets the player's sum-of-opponents score.</summary>
    public decimal SOS => _player.SOS;

    /// <summary>Gets the player's sum-of-opponents-sum-of-opponents score.</summary>
    public decimal SOSOS => _player.SOSOS;

    /// <summary>Gets the player's sum-of-defeated-opponents score.</summary>
    public decimal SODOS => _player.SODOS;

    /// <summary>Gets the player's result in round 1.</summary>
    public string R1 => RoundResult(0);

    /// <summary>Gets the player's result in round 2.</summary>
    public string R2 => RoundResult(1);

    /// <summary>Gets the player's result in round 3.</summary>
    public string R3 => RoundResult(2);

    /// <summary>Gets the player's result in round 4.</summary>
    public string R4 => RoundResult(3);

    /// <summary>Gets the player's result in round 5.</summary>
    public string R5 => RoundResult(4);

    /// <summary>Gets the player's result in round 6.</summary>
    public string R6 => RoundResult(5);

    /// <summary>Gets the player's result in round 7.</summary>
    public string R7 => RoundResult(6);

    /// <summary>Gets the player's result in round 8.</summary>
    public string R8 => RoundResult(7);

    /// <summary>Gets the player's result in round 9.</summary>
    public string R9 => RoundResult(8);

    /// <summary>Gets the player's result in round 10.</summary>
    public string R10 => RoundResult(9);

    /// <summary>
    /// Formats the player's result for a zero-based round index.
    /// </summary>
    /// <param name="roundIndex">The zero-based round index from 0 through 9.</param>
    /// <returns>
    /// <c>-</c> when the player does not play, <c>?</c> when the player plays but has no result,
    /// or text containing the opponent place, result, color and handicap.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="roundIndex"/> is outside 0 through 9.</exception>
    public string RoundResult(int roundIndex)
    {
        if (roundIndex is < 0 or > 9)
            throw new ArgumentOutOfRangeException(
                nameof(roundIndex),
                "Round index must be between 0 and 9.");

        return GetRoundResult((sbyte)roundIndex);
    }

    /// <summary>Gets the result text for the player in a specific round.</summary>
    /// <param name="roundNumber">The zero-based round index.</param>
    private string GetRoundResult(sbyte roundNumber)
    {
        if (_player.RoundsPlaying.Contains(roundNumber))
        {
            if (_player.Pairings.TryGetValue(roundNumber, out Pairing? pairing))
                return GetPairingResult(pairing);

            return Utils.QUESTION_MARK;
        }

        return Utils.DASH;
    }

    /// <summary>Formats the player's side, opponent, result and handicap for a pairing.</summary>
    /// <param name="pairing">The pairing containing the player.</param>
    /// <returns>Text in the wallist result format, or an exclamation mark if the player is not in the pairing.</returns>
    private string GetPairingResult(Pairing pairing)
    {
        if (!_player.Equals(pairing.Black) && !_player.Equals(pairing.White))
            return Utils.EXCLAMATION_MARK;

        bool isBlack = _player.Equals(pairing.Black);
        Player opponent = isBlack ? pairing.White : pairing.Black;
        string color = isBlack ? "b" : "w";

        string result = pairing.Result switch
        {
            Result.NONE => Utils.QUESTION_MARK,
            Result.BLACK_WON => isBlack ? Utils.PLUS : Utils.DASH,
            Result.WHITE_WON => isBlack ? Utils.DASH : Utils.PLUS,
            Result.DRAW => Utils.EQUALS,
            Result.BOTH_WON => Utils.PLUS,
            Result.BOTH_LOST => Utils.DASH,
            _ => Utils.QUESTION_MARK,
        };

        return pairing.Handicap == 0
            ? $"{opponent.Place}{result}/{color}"
            : $"{opponent.Place}{result}/{color}{pairing.Handicap}";
    }

    /// <summary>Gets the player's points formatted for EGD export.</summary>
    public string EGDPoints => ToEGD(_player.Points);

    /// <summary>Gets the player's score formatted for EGD export.</summary>
    public string EGDScore => ToEGD(_player.Score);

    /// <summary>Gets the player's extended score formatted for EGD export.</summary>
    public string EGDScoreX => ToEGD(_player.ScoreX);

    /// <summary>Gets the player's SOS formatted for EGD export.</summary>
    public string EGDSOS => ToEGD(_player.SOS);

    /// <summary>Gets the player's SOSOS formatted for EGD export.</summary>
    public string EGDSOSOS => ToEGD(_player.SOSOS);

    /// <summary>Gets the player's SODOS formatted for EGD export.</summary>
    public string EGDSODOS => ToEGD(_player.SODOS);

    /// <summary>Gets an independent copy of the player's EGD data.</summary>
    internal EGD_Data EgdData => new(_player.Data);

    /// <summary>Formats a decimal value for EGD output using an equals suffix for fractional values.</summary>
    private static string ToEGD(decimal value) => value % 1 > 0
        ? Math.Floor(value).ToString() + Utils.EQUALS
        : Math.Floor(value).ToString();

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as PlayerViewModel);

    /// <summary>Determines whether <paramref name="other"/> wraps the same player.</summary>
    /// <param name="other">The view model to compare.</param>
    /// <returns><see langword="true"/> if both wrap the same player; otherwise <see langword="false"/>.</returns>
    public bool Equals(PlayerViewModel? other) => other is not null
        && EqualityComparer<Player>.Default.Equals(Player, other.Player);

    /// <inheritdoc/>
    public override int GetHashCode() => _player.GetHashCode();

    /// <summary>Determines whether two view models wrap the same player.</summary>
    public static bool operator ==(PlayerViewModel? left, PlayerViewModel? right)
        => left is null ? right is null : left.Equals(right);

    /// <summary>Determines whether two view models wrap different players.</summary>
    public static bool operator !=(PlayerViewModel? left, PlayerViewModel? right)
        => !(left == right);
}
