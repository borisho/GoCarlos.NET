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
using GoCarlos.NET.Models.Egd;
using GoCarlos.NET.Services.Api;

namespace GoCarlos.NET.Tests;

internal static class TestExtensions
{
    public static void Replace(this ITournamentState state, Tournament tournament)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (state.TrySwap(tournament)) state.NotifyReplaced(tournament);
    }

    public static Player CreatePlayer(
        string name,
        string lastName,
        sbyte numberOfRounds = 5) =>
        new(new EGD_Data
        {
            Name = name,
            Last_Name = lastName,
            Grade = "1d",
            Gor = "2100"
        }, numberOfRounds);
}
