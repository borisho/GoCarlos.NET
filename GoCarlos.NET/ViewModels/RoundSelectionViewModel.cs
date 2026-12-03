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

public sealed partial class RoundSelectionViewModel(sbyte roundNumber, bool selected) : ObservableObject
{
    public sbyte RoundNumber { get; } = roundNumber;

    public string Label => $"{RoundNumber + 1}. Kolo";

    [ObservableProperty]
    public partial bool IsSelected { get; set; } = selected;
}
