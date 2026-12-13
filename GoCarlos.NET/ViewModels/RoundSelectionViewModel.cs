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

namespace GoCarlos.NET.ViewModels;

/// <summary>
/// Represents one selectable tournament round in the add/edit player window.
/// </summary>
/// <param name="roundNumber">The zero-based round index.</param>
/// <param name="selected">Whether the round is initially selected.</param>
public sealed partial class RoundSelectionViewModel(sbyte roundNumber, bool selected) : ObservableObject
{
    /// <summary>Gets the zero-based round index.</summary>
    public sbyte RoundNumber { get; } = roundNumber;

    /// <summary>Gets the localized one-based round label shown to the user.</summary>
    public string Label => $"{RoundNumber + 1}. Kolo";

    /// <summary>Gets or sets whether the player participates in this round.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; } = selected;
}
