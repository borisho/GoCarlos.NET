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

namespace GoCarlos.NET.Services.Api;

/// <summary>
/// Calculates derived tournament standings and tie-break criteria.
/// </summary>
public interface ICriteriaCalculator
{
    /// <summary>
    /// Recalculates player scores, tie-break values and places for the supplied round.
    /// </summary>
    /// <param name="tournament">The tournament whose standings are recalculated.</param>
    /// <param name="roundNumber">The number of rounds whose results are included.</param>
    void Calculate(Tournament tournament, sbyte roundNumber);
}
