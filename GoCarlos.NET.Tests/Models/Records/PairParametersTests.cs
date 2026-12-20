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
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Pairings.Records;

namespace GoCarlos.NET.Tests.Models.Records;

public class PairParametersTests
{
    [Fact]
    public void PositionalConstructor_AssignsEveryValue()
    {
        var round = new Round(3);

        var parameters = new PairParameters(
            round,
            true,
            2,
            false,
            true,
            PairingMethod.Cross,
            PairingMethod.Strongest,
            PairingMethod.Weakest);

        Assert.Same(round, parameters.Round);
        Assert.True(parameters.AvoidSameCityPairing);
        Assert.Equal(2, parameters.HandicapReduction);
        Assert.False(parameters.HandicapBasedMm);
        Assert.True(parameters.HandicapMaxNine);
        Assert.Equal(PairingMethod.Cross, parameters.TopGroupPairingMethod);
        Assert.Equal(PairingMethod.Strongest, parameters.PairingMethod);
        Assert.Equal(PairingMethod.Weakest, parameters.AdditionMethod);
    }

    [Fact]
    public void RecordEquality_UsesAllPositionalValues()
    {
        var round = new Round(3);
        var equal = new PairParameters(
            round, true, 2, false, true,
            PairingMethod.Cross, PairingMethod.Strongest, PairingMethod.Weakest);
        var sameValues = new PairParameters(
            round, true, 2, false, true,
            PairingMethod.Cross, PairingMethod.Strongest, PairingMethod.Weakest);
        var different = equal with { HandicapReduction = 3 };

        Assert.Equal(equal, sameValues);
        Assert.Equal(equal.GetHashCode(), sameValues.GetHashCode());
        Assert.NotEqual(equal, different);
    }
}
