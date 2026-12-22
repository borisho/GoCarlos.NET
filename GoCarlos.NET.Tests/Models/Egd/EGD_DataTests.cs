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
using Newtonsoft.Json;

namespace GoCarlos.NET.Tests.Models;

public class EGD_DataTests
{
    [Fact]
    public void ParameterlessConstructor_InitializesEveryPropertyWithEmptyString()
    {
        var data = new EGD_Data();

        Assert.Equal("", data.Retcode);
        Assert.Equal("", data.Pin_Player);
        Assert.Equal("", data.AGAID);
        Assert.Equal("", data.Last_Name);
        Assert.Equal("", data.Name);
        Assert.Equal("", data.Country_Code);
        Assert.Equal("", data.Club);
        Assert.Equal("", data.Grade);
        Assert.Equal("", data.Grade_n);
        Assert.Equal("", data.EGF_Placement);
        Assert.Equal("", data.Gor);
        Assert.Equal("", data.DGor);
        Assert.Equal("", data.Proposed_Grade);
        Assert.Equal("", data.Tot_Tournaments);
        Assert.Equal("", data.Last_Appearance);
        Assert.Equal("", data.Elab_Date);
        Assert.Equal("", data.Hidden_History);
        Assert.Equal("", data.Real_Last_Name);
        Assert.Equal("", data.Real_Name);
    }

    [Fact]
    public void CompleteConstructor_AssignsEveryProperty()
    {
        var data = CreatePopulatedData();

        AssertPopulatedData(data);
    }

    [Fact]
    public void CopyConstructor_CopiesAllProperties()
    {
        var original = CreatePopulatedData();

        var copy = new EGD_Data(original);

        AssertPopulatedData(copy);
    }

    [Fact]
    public void CopyConstructor_ProducesIndependentObjectState()
    {
        var original = CreatePopulatedData();
        var copy = new EGD_Data(original)
        {
            Name = "Changed",
            Grade = "30k"
        };

        Assert.Equal("Player", original.Name);
        Assert.Equal("1d", original.Grade);
        Assert.Equal("Changed", copy.Name);
        Assert.Equal("30k", copy.Grade);
    }

    [Fact]
    public void CopyConstructor_NullSource_LeavesPropertiesEmpty()
    {
        EGD_Data source = null!;

        var copy = new EGD_Data(source);

        Assert.Equal("", copy.Retcode);
        Assert.Equal("", copy.Name);
        Assert.Equal("", copy.Real_Name);
    }

    [Fact]
    public void Properties_SetAndGetValues()
    {
        var data = new EGD_Data
        {
            Retcode = "RET",
            Pin_Player = "PIN",
            AGAID = "AGA",
            Last_Name = "Last",
            Name = "Name",
            Country_Code = "SK",
            Club = "Club",
            Grade = "2d",
            Grade_n = "31",
            EGF_Placement = "Placement",
            Gor = "2200",
            DGor = "10",
            Proposed_Grade = "1d",
            Tot_Tournaments = "42",
            Last_Appearance = "2026-01-01",
            Elab_Date = "2026-01-02",
            Hidden_History = "History",
            Real_Last_Name = "RealLast",
            Real_Name = "RealName"
        };

        Assert.Equal("RET", data.Retcode);
        Assert.Equal("PIN", data.Pin_Player);
        Assert.Equal("AGA", data.AGAID);
        Assert.Equal("Last", data.Last_Name);
        Assert.Equal("Name", data.Name);
        Assert.Equal("SK", data.Country_Code);
        Assert.Equal("Club", data.Club);
        Assert.Equal("2d", data.Grade);
        Assert.Equal("31", data.Grade_n);
        Assert.Equal("Placement", data.EGF_Placement);
        Assert.Equal("2200", data.Gor);
        Assert.Equal("10", data.DGor);
        Assert.Equal("1d", data.Proposed_Grade);
        Assert.Equal("42", data.Tot_Tournaments);
        Assert.Equal("2026-01-01", data.Last_Appearance);
        Assert.Equal("2026-01-02", data.Elab_Date);
        Assert.Equal("History", data.Hidden_History);
        Assert.Equal("RealLast", data.Real_Last_Name);
        Assert.Equal("RealName", data.Real_Name);
    }

    [Fact]
    public void Properties_NullValuesAreExposedAsEmptyStrings()
    {
        var data = new EGD_Data
        {
            Retcode = null!,
            Pin_Player = null!,
            AGAID = null!,
            Last_Name = null!,
            Name = null!,
            Country_Code = null!,
            Club = null!,
            Grade = null!,
            Grade_n = null!,
            EGF_Placement = null!,
            Gor = null!,
            DGor = null!,
            Proposed_Grade = null!,
            Tot_Tournaments = null!,
            Last_Appearance = null!,
            Elab_Date = null!,
            Hidden_History = null!,
            Real_Last_Name = null!,
            Real_Name = null!
        };

        Assert.Equal("", data.Retcode);
        Assert.Equal("", data.Pin_Player);
        Assert.Equal("", data.AGAID);
        Assert.Equal("", data.Last_Name);
        Assert.Equal("", data.Name);
        Assert.Equal("", data.Country_Code);
        Assert.Equal("", data.Club);
        Assert.Equal("", data.Grade);
        Assert.Equal("", data.Grade_n);
        Assert.Equal("", data.EGF_Placement);
        Assert.Equal("", data.Gor);
        Assert.Equal("", data.DGor);
        Assert.Equal("", data.Proposed_Grade);
        Assert.Equal("", data.Tot_Tournaments);
        Assert.Equal("", data.Last_Appearance);
        Assert.Equal("", data.Elab_Date);
        Assert.Equal("", data.Hidden_History);
        Assert.Equal("", data.Real_Last_Name);
        Assert.Equal("", data.Real_Name);
    }

    [Fact]
    public void JsonRoundTrip_PreservesAllPopulatedFields()
    {
        var original = CreatePopulatedData();

        string json = JsonConvert.SerializeObject(original);
        var restored = JsonConvert.DeserializeObject<EGD_Data>(json);

        Assert.NotNull(restored);
        AssertPopulatedData(restored);
    }

    private static EGD_Data CreatePopulatedData()
    {
        return new EGD_Data(
            "RET",
            "PIN",
            "AGA",
            "Surname",
            "Player",
            "SK",
            "Club",
            "1d",
            "30",
            "Placement",
            "2100",
            "10",
            "1d",
            "42",
            "2026-01-01",
            "2026-01-02",
            "History",
            "RealSurname",
            "RealPlayer");
    }

    private static void AssertPopulatedData(EGD_Data data)
    {
        Assert.Equal("RET", data.Retcode);
        Assert.Equal("PIN", data.Pin_Player);
        Assert.Equal("AGA", data.AGAID);
        Assert.Equal("Surname", data.Last_Name);
        Assert.Equal("Player", data.Name);
        Assert.Equal("SK", data.Country_Code);
        Assert.Equal("Club", data.Club);
        Assert.Equal("1d", data.Grade);
        Assert.Equal("30", data.Grade_n);
        Assert.Equal("Placement", data.EGF_Placement);
        Assert.Equal("2100", data.Gor);
        Assert.Equal("10", data.DGor);
        Assert.Equal("1d", data.Proposed_Grade);
        Assert.Equal("42", data.Tot_Tournaments);
        Assert.Equal("2026-01-01", data.Last_Appearance);
        Assert.Equal("2026-01-02", data.Elab_Date);
        Assert.Equal("History", data.Hidden_History);
        Assert.Equal("RealSurname", data.Real_Last_Name);
        Assert.Equal("RealPlayer", data.Real_Name);
    }
}
