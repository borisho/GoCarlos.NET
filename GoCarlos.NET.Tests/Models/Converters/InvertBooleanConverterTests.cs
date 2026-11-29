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

using GoCarlos.NET.Models.Converters;
using System.Globalization;

namespace GoCarlos.NET.Tests.Models.Converters;

public class InvertBooleanConverterTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(null, true)]
    public void ConvertReturnsExpectedValue(bool? value, bool expected)
    {
        var converter = new InvertBooleanConverter();
        object? input = value.HasValue ? value.Value : null;

        Assert.Equal(expected, (bool)converter.Convert(input!, typeof(bool), new object(), CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(null, false)]
    public void ConvertBackReturnsExpectedValue(bool? value, bool expected)
    {
        var converter = new InvertBooleanConverter();
        object? input = value.HasValue ? value.Value : null;

        Assert.Equal(expected, (bool)converter.ConvertBack(input!, typeof(bool), new object(), CultureInfo.InvariantCulture));
    }
}
