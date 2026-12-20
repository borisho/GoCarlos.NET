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

using GoCarlos.NET.Models.Enums;
using System.Collections.Generic;
using System.Linq;

namespace GoCarlos.NET.Pairings.Records;

public sealed record PairingGenerationResult
{
    public PairingGenerationStatus Status { get; }

    public IReadOnlyList<Match> Pairings { get; }

    public IReadOnlyList<Rematch> Rematches { get; }

    private PairingGenerationResult(
        PairingGenerationStatus status,
        IReadOnlyList<Match> pairings,
        IReadOnlyList<Rematch>? rematches = null)
    {
        Status = status;
        Pairings = pairings;
        Rematches = rematches ?? [];
    }

    public static PairingGenerationResult Succeeded(List<Match> pairings, sbyte roundIndex)
        => new(PairingGenerationStatus.Success, pairings, FindRematches(pairings, roundIndex));

    public static PairingGenerationResult NoValidPairing()
        => new(PairingGenerationStatus.NoValidPairing, []);

    public static PairingGenerationResult Cancelled()
        => new(PairingGenerationStatus.Cancelled, []);

    public static PairingGenerationResult ByeAlreadyAssigned()
        => new(PairingGenerationStatus.ByeAlreadyAssigned, []);

    private static List<Rematch> FindRematches(List<Match> pairings, sbyte roundIndex)
    {
        List<Rematch> rematches = [];

        foreach (Match pairing in pairings)
        {
            List<sbyte> rounds = [.. pairing.P1.Player.Opponents
                .Where(opponent => opponent.Key != roundIndex && opponent.Value.Equals(pairing.P2.Player))
                .Select(opponent => opponent.Key)
                .Order()];

            if (rounds.Count > 0)
            {
                rematches.Add(new Rematch(pairing.P1, pairing.P2, rounds));
            }
        }

        return rematches;
    }
}
