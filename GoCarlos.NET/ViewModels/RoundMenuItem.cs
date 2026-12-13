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

using System.Windows.Input;

namespace GoCarlos.NET.ViewModels;

/// <summary>
/// Represents one selectable round in a menu.
/// </summary>
/// <param name="Index">The zero-based round index.</param>
/// <param name="Command">
/// The command to execute when the round is selected.
/// </param>
public sealed record RoundMenuItem(sbyte Index, ICommand Command)
{
    /// <summary>
    /// Gets the one-based round number shown to the user.
    /// </summary>
    public int Number => Index + 1;
}
