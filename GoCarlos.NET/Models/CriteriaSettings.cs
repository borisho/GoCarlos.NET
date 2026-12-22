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

using CommunityToolkit.Mvvm.ComponentModel;
using GoCarlos.NET.Exceptions;
using GoCarlos.NET.Models.Collections;
using GoCarlos.NET.Models.Converters;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Models.Records;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GoCarlos.NET.Models;

[JsonObject(IsReference = false)]
public partial class CriteriaSettings : ObservableObject
{
    private static readonly IReadOnlyDictionary<CriteriaType, Criteria> allCriterias =
        new ReadOnlyDictionary<CriteriaType, Criteria>(new Dictionary<CriteriaType, Criteria>
    {
        { CriteriaType.NUL, new Criteria(CriteriaType.NUL, "Null", "Bez parametra") },
        { CriteriaType.POV, new Criteria(CriteriaType.POV, "Počet výhier", "") },
        { CriteriaType.MMS, new Criteria(CriteriaType.MMS, "McMahon skóre", "") },
        { CriteriaType.RAT, new Criteria(CriteriaType.RAT, "Rating", "Rating od -900 do ∞") },
        { CriteriaType.TRD, new Criteria(CriteriaType.TRD, "Trieda", "Trieda od 9d do 30k") },
        { CriteriaType.SOS, new Criteria(CriteriaType.SOS, "SOS", "Súčet skóre súperov") },
        { CriteriaType.SDS, new Criteria(CriteriaType.SDS, "SODOS", "Súčet skóre porazených súperov") },
        { CriteriaType.SSS, new Criteria(CriteriaType.SSS, "SOSOS", "Súčet SOS súperov") },
        {
            CriteriaType.VZP,
            new Criteria(CriteriaType.VZP, "Vzájomná partia", "Víťaz vzájomnej partie berie lepšiu priečku")
        }
    });

    [ObservableProperty]
    [JsonProperty]
    [JsonConverter(typeof(CriteriaCollectionConverter))]
    public partial ObservableCollection<Criteria> Criterias { get; private set; } = new FixedCriteriaCollection(
    [
        AllCriteriaDict[CriteriaType.MMS],
        AllCriteriaDict[CriteriaType.SDS],
        AllCriteriaDict[CriteriaType.SOS],
        AllCriteriaDict[CriteriaType.VZP],
        AllCriteriaDict[CriteriaType.NUL]
    ]);

    [JsonConstructor]
    public CriteriaSettings()
    {
    }

    public CriteriaSettings(IEnumerable<Criteria> criterias)
    {
        Criterias = new FixedCriteriaCollection(criterias);
    }

    public static IReadOnlyDictionary<CriteriaType, Criteria> AllCriteriaDict => allCriterias;

    public static Criteria[] AllCriteria => [.. allCriterias.Values];

    /// <summary>
    /// Replaces all five criteria, preserving collection identity and allowing duplicates.
    /// </summary>
    /// <remarks>
    /// The complete input is valdiated before any mutation. A successful batch raises one Reset,
    /// even if the values are unchanged. Bound collections must be updated on their UI thread.
    /// If a subscriber throws, the criteria remain committed and a <see cref="CriteriaNotificationException"/> is thrown.
    /// </remarks>
    public void ApplyCriteria(IEnumerable<Criteria> criterias)
    {
        ArgumentNullException.ThrowIfNull(criterias);

        Criteria[] items = [.. criterias];
        if (items.Length != FixedCriteriaCollection.RequiredCount)
            throw new ArgumentException("Exactly five criteria are required.", nameof(criterias));

        for (int i = 0; i < items.Length; i++)
            items[i] = NormalizeCriterion(items[i], $"{nameof(criterias)}[{i}]");

        GetFixedCriteria().ReplaceAll(items);
    }

    internal static Criteria NormalizeCriterion(Criteria criteria, string field)
    {
        ArgumentNullException.ThrowIfNull(criteria, field);
        if (!AllCriteriaDict.TryGetValue(criteria.Type, out Criteria? known)
            || known != criteria)
            throw new ArgumentException("Criteria must match a known definition.", field);
        return known;
    }

    internal void EnsureCanApplyCriteria() => GetFixedCriteria().EnsureCanReplaceAll();

    private FixedCriteriaCollection GetFixedCriteria() => Criterias as FixedCriteriaCollection
        ?? throw new InvalidOperationException("Criteria collection must be fixed-size.");
}