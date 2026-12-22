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

using GoCarlos.NET.Models.Egd;
using System.Threading;
using System.Threading.Tasks;

namespace GoCarlos.NET.Services.Api;

/// <summary>
/// Defines operations for searching the EGD player database by player number or name.
/// </summary>
public interface IEgdService
{
    /// <summary>
    /// Searches for an EGD player using the player's PIN.
    /// </summary>
    /// <param name="pin">The PIN identifying the player.</param>
    /// <param name="token">The token used to request cancellation of the search.</param>
    /// <returns>
    /// A task whose result contains the matching <see cref="EGD_Data"/>, or <see langword="null"/>
    /// when no player matches.
    /// </returns>
    Task<EGD_Data?> SearchByPinAsync(string pin, CancellationToken token);

    /// <summary>
    /// Searches for EGD players using the player's last and first names.
    /// </summary>
    /// <param name="lastName">The player's last name.</param>
    /// <param name="firstName">The player's first name.</param>
    /// <param name="token">The token used to request cancellation of the search.</param>
    /// <returns>
    /// A task whose result contains matching EGD player records, or <see langword="null"/> when
    /// no result is available.
    /// </returns>
    Task<EGD_DataList?> SearchByDataAsync(string lastName, string firstName, CancellationToken token);
}
