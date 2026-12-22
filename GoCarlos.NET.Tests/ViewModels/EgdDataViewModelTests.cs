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
using GoCarlos.NET.ViewModels;

namespace GoCarlos.NET.Tests.ViewModels;

public class EgdDataViewModelTests
{
    [Fact]
    public void ApplyForm_CopiesDataWithoutSharingReference()
    {
        EGD_Data source = new()
        {
            Name = "Test",
            Last_Name = "Player",
            Club = "Club",
            Gor = "2200"
        };

        EgdDataViewModel viewModel = new(source);
        source.Name = "Changed source";

        Assert.Equal("Test", viewModel.Name);
        Assert.Equal("Player", viewModel.Last_Name);
        Assert.Equal("Club", viewModel.Club);
        Assert.Equal("2200", viewModel.Gor);
    }

    [Fact]
    public void ToEgdData_CreatesIndependentCopy()
    {
        EgdDataViewModel viewModel = new()
        {
            Name = "Test",
            Last_Name = "Player",
            Grade = "5k",
            Gor = "2200"
        };

        EGD_Data first = viewModel.ToEgdData();
        viewModel.Name = "Changed";

        Assert.Equal("Test", first.Name);
        Assert.Equal("Player", first.Last_Name);
        Assert.Equal("5k", first.Grade);
        Assert.Equal("2200", first.Gor);
    }
}
