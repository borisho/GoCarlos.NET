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

using System.Collections.Generic;

namespace GoCarlos.NET.Export.Records;

/// <summary>Immutable player values used in wallist and EGD exports.</summary>
public sealed record PlayerExportData(
    int Place,
    bool SharedPlace,
    string FullName,
    string Club,
    string Grade,
    int Gor,
    string State,
    int NrW,
    int PairingBalancer,
    decimal Points,
    decimal ScoreX,
    decimal Score,
    decimal SOS,
    decimal SOSOS,
    decimal SODOS,
    string EGDPoints,
    string EGDScore,
    string EGDScoreX,
    string EGDSOS,
    string EGDSOSOS,
    string EGDSODOS,
    IReadOnlyList<string> RoundResults);
