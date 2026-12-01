// Copyright(C) 2023 Boris Dovčík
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
using System.Windows;

namespace GoCarlos.NET.Tests.Models.Converters;

public class RoundIndexToVisibilityConverterTests
{
    private readonly RoundIndexToVisibilityConverter converter = new();

    [Theory]
    [InlineData(5, "0", Visibility.Visible)]
    [InlineData(5, "4", Visibility.Visible)]
    [InlineData(5, "5", Visibility.Collapsed)]
    [InlineData(1, "1", Visibility.Collapsed)]
    [InlineData(0, "0", Visibility.Collapsed)]
    public void Convert_ComparesRoundIndexToRoundCount(int roundCount, string roundIndex, Visibility expected)
    {
        Assert.Equal(expected, converter.Convert(roundCount, typeof(Visibility), roundIndex, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Convert_AcceptsSbyteAndIntParameters()
    {
        Assert.Equal(Visibility.Visible, converter.Convert((sbyte)3, typeof(Visibility), 2, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(null, "0")]
    [InlineData(5, null)]
    [InlineData(5, "abc")]
    [InlineData("abc", "0")]
    public void Convert_ReturnsCollapsedForInvalidInput(object? value, object? parameter)
    {
        Assert.Equal(Visibility.Collapsed, converter.Convert(value!, typeof(Visibility), parameter!, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void ConvertBack_NotSupported()
    {
        Assert.Throws<NotSupportedException>(() =>
            converter.ConvertBack(Visibility.Visible, typeof(int), "0", CultureInfo.InvariantCulture));
    }
}
