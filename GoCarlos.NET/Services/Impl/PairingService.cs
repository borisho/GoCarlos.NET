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
using GoCarlos.NET.Models.Records;
using GoCarlos.NET.Pairings;
using GoCarlos.NET.Services.Api;
using System;
using System.Collections.Generic;

namespace GoCarlos.NET.Services.Impl;

public class PairingService : IPairingService
{
    private readonly Func<string, string, bool> _confirmCollision;

    public PairingService() : this(new WpfDialogService()) { }
    public PairingService(IDialogService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        _confirmCollision = service.Confirm;
    }
    public PairingGenerationResult Generate(PairParameters parameters, List<Player> players)
        => Generator.Pair(parameters, players, _confirmCollision);
    public List<(PlayerWrapper P1, PlayerWrapper P2)>? GenerateMsr(List<Player> players)
        => MsrGenerator.Pair(players);
}
