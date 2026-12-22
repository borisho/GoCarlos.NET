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
using GoCarlos.NET.Models.Records;
using Newtonsoft.Json;

namespace GoCarlos.NET.Tests.Models.Records;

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
    public void WithExpression_CreatesChangedRecordWithoutMutatingOriginal()
    {
        var original = new Criteria(CriteriaType.MMS, "McMahon", "Tournament score");

        var changed = original with
        {
            Type = CriteriaType.SOS,
            Name = "Opponent score",
            Description = "Sum of opponent scores"
        };

        Assert.Equal(CriteriaType.MMS, original.Type);
        Assert.Equal("McMahon", original.Name);
        Assert.Equal("Tournament score", original.Description);
        Assert.Equal(CriteriaType.SOS, changed.Type);
        Assert.Equal("Opponent score", changed.Name);
        Assert.Equal("Sum of opponent scores", changed.Description);
        Assert.Equal("SOS", changed.Abbreviation);
    }

    [Fact]
    public void RecordEquality_ComparesTypeNameAndDescription()
    {
        var first = new Criteria(CriteriaType.MMS, "McMahon", "Tournament score");
        var sameValues = new Criteria(CriteriaType.MMS, "McMahon", "Tournament score");
        var different = first with { Description = "Different" };

        Assert.Equal(first, sameValues);
        Assert.Equal(first.GetHashCode(), sameValues.GetHashCode());
        Assert.NotEqual(first, different);
    }

    [Fact]
    public void JsonRoundTrip_SerializesOnlyTypeAndRestoresCanonicalMetadata()
    {
        var original = new Criteria(CriteriaType.MMS, "Custom name", "Custom description");

        string json = JsonConvert.SerializeObject(original);
        var restored = JsonConvert.DeserializeObject<Criteria>(json);

        Assert.NotNull(restored);
        Assert.Equal("{\"Type\":2}", json);
        Assert.Equal(CriteriaSettings.AllCriteriaDict[CriteriaType.MMS], restored);
        Assert.Equal(original.Abbreviation, restored.Abbreviation);
        Assert.NotEqual(original.Name, restored.Name);
        Assert.NotEqual(original.Description, restored.Description);
    }

    [Fact]
    public void JsonRoundTrip_IgnoresLegacyDisplayMetadata()
    {
        const string json = "{\"Type\":2,\"Name\":\"Old name\",\"Description\":\"Old description\"}";

        Criteria? restored = JsonConvert.DeserializeObject<Criteria>(json);

        Assert.Equal(CriteriaSettings.AllCriteriaDict[CriteriaType.MMS], restored);
    }
}
