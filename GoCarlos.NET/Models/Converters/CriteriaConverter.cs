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

using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Models.Records;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;

namespace GoCarlos.NET.Models.Converters;

public sealed class CriteriaConverter : JsonConverter
{
    public override bool CanConvert(Type objectType)
        => objectType == typeof(Criteria);

    public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null)
        {
            return null;
        }

        JObject json = JObject.Load(reader);
        JToken typeToken = json["Type"]
            ?? throw new JsonSerializationException("Criteria JSON must contain a Type property.");
        CriteriaType type = typeToken.ToObject<CriteriaType>(serializer);

        if (!CriteriaSettings.AllCriteriaDict.TryGetValue(type, out Criteria? criteria))
        {
            throw new JsonSerializationException($"Unknown criteria type '{typeToken}'.");
        }

        return criteria;
    }

    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value is null)
        {
            writer.WriteNull();
            return;
        }

        Criteria criteria = (Criteria)value;
        writer.WriteStartObject();
        writer.WritePropertyName("Type");
        serializer.Serialize(writer, criteria.Type);
        writer.WriteEndObject();
    }
}
