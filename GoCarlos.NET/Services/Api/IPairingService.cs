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
using GoCarlos.NET.Pairings;
using GoCarlos.NET.Pairings.Records;
using System.Collections.Generic;

namespace GoCarlos.NET.Services.Api;

/// <summary>
/// Generates pairings for a tournament round.
/// </summary>
/// <remarks>
/// The pairing generators keep state in static fields, so call these methods from one thread at a time.
/// The methods only calculate pairings. The caller adds them to the round.
/// </remarks>
public interface IPairingService
{
    /// <summary>
    /// Pairs the players using the pairing methods set for the tournament.
    /// </summary>
    /// <param name="parameters">The round to pair and the tournament's pairing and handicap settings.</param>
    /// <param name="players">
    /// The players to pair, ordered by the tournament criteria.
    /// </param>
    /// <param name="byePlayer">
    /// The BYE player. When provided and the number of <paramref name="players"/> is odd,
    /// it is added to the end of the list before pairing.
    /// </param>
    /// <returns>
    /// A result with <see cref="Models.Enums.PairingGenerationStatus.Success"/> and the pairings,
    /// <see cref="Models.Enums.PairingGenerationStatus.NoValidPairing"/> when no valid pairing exists
    /// (including an empty player list), <see cref="Models.Enums.PairingGenerationStatus.ByeAlreadyAssigned"/>
    /// when the number of players is odd and the BYE player is already paired in the round,
    /// or <see cref="Models.Enums.PairingGenerationStatus.Cancelled"/> 
    /// when no pairing without rematches exists and the user declines to allow rematches.
    /// <see cref="PairingGenerationResult.Rematches"/> lists the rematches used
    /// when the user allows to pair players who already played each other.
    /// </returns>
    PairingGenerationResult Generate(PairParameters parameters, List<Player> players, Player? byePlayer = null);

    /// <summary>
    /// Pairs the players using the original GoCarlos (MSR) algorithm.
    /// </summary>
    /// <param name="players">
    /// The players to pair, ordered by the tournament criteria. The list must have an even number of players,
    /// so the caller adds the BYE player when needed.
    /// </param>
    /// <returns>
    /// The pairs of players, or <see langword="null"/> when the list is empty, has an odd number of players,
    /// or cannot be paired without repeating opponents.
    /// </returns>
    List<(PlayerWrapper P1, PlayerWrapper P2)>? GenerateMsr(List<Player> players);
}
