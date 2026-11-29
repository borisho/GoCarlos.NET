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

namespace GoCarlos.NET.Tests.Models;

public class CriteriaTests
{
    [Fact]
    public void Constructor_InitializesTypeNameDescriptionAndAbbreviation()
    {
        var criteria = new Criteria(CriteriaType.MMS, "McMahon", "Tournament score");

        Assert.Equal(CriteriaType.MMS, criteria.Type);
        Assert.Equal("McMahon", criteria.Name);
        Assert.Equal("Tournament score", criteria.Description);
        Assert.Equal(nameof(CriteriaType.MMS), criteria.Abbreviation);
    }

    [Fact]
    public void Properties_CanBeUpdatedIndependently()
    {
        var criteria = new Criteria(CriteriaType.MMS, "McMahon", "Tournament score")
        {
            Type = CriteriaType.SOS,
            Name = "Opponent score",
            Description = "Sum of opponent scores",
            Abbreviation = "SOS*"
        };

        Assert.Equal(CriteriaType.SOS, criteria.Type);
        Assert.Equal("Opponent score", criteria.Name);
        Assert.Equal("Sum of opponent scores", criteria.Description);
        Assert.Equal("SOS*", criteria.Abbreviation);
    }
}
