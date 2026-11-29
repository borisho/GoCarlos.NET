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
using GoCarlos.NET.Models.Converters;
using Newtonsoft.Json;

namespace GoCarlos.NET.Tests.Models.Converters;

public class DecimalConverterTests
{
    [Fact]
    public void CanConvertOnlyDecimal()
    {
        var converter = new DecimalConverter();

        Assert.True(converter.CanConvert(typeof(decimal)));
        Assert.False(converter.CanConvert(typeof(double)));
        Assert.False(converter.CanConvert(typeof(string)));
        Assert.False(converter.CanWrite);
    }

    [Theory]
    [InlineData("12.5", 12.5)]
    [InlineData("-4", -4)]
    [InlineData("0", 0)]
    [InlineData("1E+3", 1000)]
    public void DeserializesValidDecimal(string json, decimal expected)
    {
        var converted = JsonConvert.DeserializeObject<decimal>(json, new DecimalConverter());

        Assert.Equal(expected, converted);
    }

    [Fact]
    public void NullValueReturnsNull()
    {
        decimal? converted = JsonConvert.DeserializeObject<decimal?>("null", new DecimalConverter());

        Assert.Null(converted);
    }

    [Theory]
    [InlineData("\"not-a-decimal\"")]
    [InlineData("{}")]
    [InlineData("[]")]
    public void InvalidValueThrowsJsonSerializationException(string json)
    {
        Assert.Throws<JsonSerializationException>(() =>
            JsonConvert.DeserializeObject<decimal>(json, new DecimalConverter()));
    }

    [Fact]
    public void WriteJsonThrowsNotImplementedException()
    {
        var converter = new DecimalConverter();
        using var stringWriter = new StringWriter();
        using var writer = new JsonTextWriter(stringWriter);

        Assert.Throws<NotImplementedException>(() =>
            converter.WriteJson(writer, 12.5m, JsonSerializer.CreateDefault()));
    }

    [Fact]
    public void SharedJsonSettingsRoundTripDecimal()
    {
        var original = new DecimalContainer { Amount = 12.345m };

        string json = JsonConvert.SerializeObject(original, Utils.JsonSerializerSettings);
        var restored = JsonConvert.DeserializeObject<DecimalContainer>(json, Utils.JsonSerializerSettings);

        Assert.NotNull(restored);
        Assert.Equal(12.345m, restored.Amount);
    }

    private sealed class DecimalContainer
    {
        public decimal Amount { get; set; }
    }
}
