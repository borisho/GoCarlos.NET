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

using GoCarlos.NET.Models.Collections;
using GoCarlos.NET.Models.Records;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GoCarlos.NET.Models.Converters;

public sealed class CriteriaCollectionConverter : JsonConverter
{
    public override bool CanConvert(Type objectType)
        => objectType == typeof(ObservableCollection<Criteria>);

    public override object ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        if (reader.TokenType != JsonToken.StartArray)
        {
            throw new JsonSerializationException("Criteria settings must be a JSON array.");
        }

        JArray array = JArray.Load(reader);
        if (array.Count != FixedCriteriaCollection.RequiredCount)
        {
            throw new JsonSerializationException(
                $"Exactly {FixedCriteriaCollection.RequiredCount} criteria are required.");
        }

        List<Criteria> criteria = [];
        foreach (JToken item in array)
        {
            Criteria criterion = item.ToObject<Criteria>(serializer)
                ?? throw new JsonSerializationException("Criteria settings cannot contain null entries.");
            criteria.Add(criterion);
        }

        return new FixedCriteriaCollection(criteria);
    }

    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value is not ObservableCollection<Criteria> criteria
            || criteria.Count != FixedCriteriaCollection.RequiredCount)
        {
            throw new JsonSerializationException(
                $"Exactly {FixedCriteriaCollection.RequiredCount} criteria are required.");
        }

        writer.WriteStartArray();

        foreach (Criteria item in criteria)
        {
            serializer.Serialize(writer, item);
        }

        writer.WriteEndArray();
    }
}
