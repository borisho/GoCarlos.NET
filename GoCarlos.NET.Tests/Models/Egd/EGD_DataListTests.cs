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

public class EGD_DataListTests
{
    [Fact]
    public void ParameterlessConstructor_LeavesPropertiesNull()
    {
        var list = new EGD_DataList();

        Assert.Null(list.Retcode);
        Assert.Null(list.Players);
    }

    [Fact]
    public void Properties_SetAndGetPopulatedValues()
    {
        var players = new[]
        {
            new EGD_Data { Name = "First", Last_Name = "Player" },
            new EGD_Data { Name = "Second", Last_Name = "Player" }
        };
        var list = new EGD_DataList
        {
            Retcode = "OK",
            Players = players
        };

        Assert.Equal("OK", list.Retcode);
        Assert.Same(players, list.Players);
        Assert.Collection(
            list.Players,
            player => Assert.Equal("First", player.Name),
            player => Assert.Equal("Second", player.Name));
    }

    [Fact]
    public void Properties_CanBeSetToNull()
    {
        var list = new EGD_DataList
        {
            Retcode = null,
            Players = null
        };

        Assert.Null(list.Retcode);
        Assert.Null(list.Players);
    }

    [Fact]
    public void JsonRoundTrip_PreservesRetcodeAndPlayers()
    {
        var original = new EGD_DataList
        {
            Retcode = "OK",
            Players =
            [
                new EGD_Data { Name = "First", Last_Name = "Player", Grade = "1d" },
                new EGD_Data { Name = "Second", Last_Name = "Player", Grade = "30k" }
            ]
        };

        string json = JsonConvert.SerializeObject(original);
        var restored = JsonConvert.DeserializeObject<EGD_DataList>(json);

        Assert.NotNull(restored);
        Assert.Equal("OK", restored.Retcode);
        Assert.NotNull(restored.Players);
        Assert.Equal(2, restored.Players.Length);
        Assert.Equal("First", restored.Players[0].Name);
        Assert.Equal("1d", restored.Players[0].Grade);
        Assert.Equal("Second", restored.Players[1].Name);
        Assert.Equal("30k", restored.Players[1].Grade);
    }

    [Fact]
    public void JsonDeserialization_MissingPropertiesProducesNulls()
    {
        var restored = JsonConvert.DeserializeObject<EGD_DataList>("{}");

        Assert.NotNull(restored);
        Assert.Null(restored.Retcode);
        Assert.Null(restored.Players);
    }
}
