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
/// Pairing generation creates proposals without mutating tournament or player collections.
/// The caller adds the returned pairings to the round. Tournament and player collections must remain
/// unchanged until generation completes.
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
    /// <param name="allowRematches">
    /// Set to <see langword="true"/> to permit pairing players who have met before.
    /// </param>
    /// <returns>
    /// A result with <see cref="Models.Enums.PairingGenerationStatus.Success"/> and the pairings,
    /// <see cref="Models.Enums.PairingGenerationStatus.NoValidPairing"/> when no valid pairing exists
    /// (including an empty player list), or <see cref="Models.Enums.PairingGenerationStatus.ByeAlreadyAssigned"/>
    /// when the number of players is odd and the BYE player is already paired in the round.
    /// <see cref="PairingGenerationResult.Rematches"/> lists the rematches used when rematches are allowed.
    /// </returns>
    PairingGenerationResult Generate(
        PairParameters parameters,
        List<Player> players,
        Player? byePlayer = null,
        bool allowRematches = false);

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
