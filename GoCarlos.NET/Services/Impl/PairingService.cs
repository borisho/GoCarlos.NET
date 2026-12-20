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
using GoCarlos.NET.Services.Api;
using System;
using System.Collections.Generic;

namespace GoCarlos.NET.Services.Impl;

/// <summary>
/// Default implementation of <see cref="IPairingService"/> that delegates to
/// <see cref="Generator"/> and <see cref="MsrGenerator"/>.
/// </summary>
public class PairingService : IPairingService
{
    /// <summary>
    /// Asks the user whether to pair two players who already played each other.
    /// </summary>
    private readonly Func<string, string, bool> _confirmCollision;

    /// <summary>
    /// Initializes a new instance of the <see cref="PairingService"/> class.
    /// </summary>
    /// <param name="service">The service used to ask the user to confirm a repeated pairing.</param>
    /// <exception cref="ArgumentNullException"><paramref name="service"/> is <see langword="null"/>.</exception>
    public PairingService(INotificationService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        _confirmCollision = service.Confirm;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Uses <see cref="Generator"/>. When only two players are left and they already played each other,
    /// the user is asked through <see cref="INotificationService.Confirm"/> whether to pair them anyway.
    /// </remarks>
    public PairingGenerationResult Generate(
        PairParameters parameters,
        List<Player> players,
        Player? byePlayer = null)
        => Generator.Pair(parameters, players, byePlayer, _confirmCollision);

    /// <inheritdoc/>
    /// <remarks>Uses <see cref="MsrGenerator"/>.</remarks>
    public List<(PlayerWrapper P1, PlayerWrapper P2)>? GenerateMsr(List<Player> players)
        => MsrGenerator.Pair(players);
}
