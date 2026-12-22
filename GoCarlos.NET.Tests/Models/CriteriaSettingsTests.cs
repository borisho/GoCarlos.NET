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

using GoCarlos.NET.Exceptions;
using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Collections;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Models.Records;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Specialized;
using System.ComponentModel;

namespace GoCarlos.NET.Tests.Models;

public class CriteriaSettingsTests
{
    [Fact]
    public void DefaultConstructor_InitializesFiveCriteriaSlots()
    {
        CriteriaSettings settings = new();

        Assert.Equal(5, settings.Criterias.Count);
        Assert.IsType<FixedCriteriaCollection>(settings.Criterias);
    }

    [Fact]
    public void EnumerableConstructor_CopiesExactlyFiveItems()
    {
        Criteria[] source = GetFiveCriteria();

        CriteriaSettings settings = new(source);

        Assert.Equal(5, settings.Criterias.Count);
        Assert.Equal(source, settings.Criterias);
        Assert.NotSame(source, settings.Criterias);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(6)]
    public void EnumerableConstructor_RejectsIncorrectItemCount(int count)
    {
        Criteria[] criteria = [.. Enumerable.Range(0, count)
            .Select(index => GetFiveCriteria()[index % FixedCriteriaCollection.RequiredCount])];

        Assert.Throws<ArgumentException>(() => new CriteriaSettings(criteria));
    }

    [Fact]
    public void CriteriaSlots_AllowReplacementButRejectSizeChanges()
    {
        CriteriaSettings settings = new();
        List<NotifyCollectionChangedAction> changes = [];
        settings.Criterias.CollectionChanged += (_, eventArgs) => changes.Add(eventArgs.Action);

        settings.Criterias[0] = CriteriaSettings.AllCriteriaDict[CriteriaType.TRD];

        Assert.Equal([NotifyCollectionChangedAction.Replace], changes);
        Assert.Throws<NotSupportedException>(() => settings.Criterias.Add(CriteriaSettings.AllCriteriaDict[CriteriaType.RAT]));
        Assert.Throws<NotSupportedException>(() => settings.Criterias.RemoveAt(0));
        Assert.Throws<NotSupportedException>(() => settings.Criterias.Clear());
        Assert.Equal(5, settings.Criterias.Count);
    }

    [Fact]
    public void ApplyCriteria_CanonicalizesDuplicatesAndRaisesOneResetEvenWhenUnchanged()
    {
        CriteriaSettings settings = new();
        var collection = settings.Criterias;
        Criteria canonical = CriteriaSettings.AllCriteriaDict[CriteriaType.SOS];
        Criteria[] proposed = [canonical with { }, canonical with { }, .. GetFiveCriteria().Skip(2)];
        List<string> events = [];
        List<Criteria[]> snapshots = [];
        ((INotifyPropertyChanged)collection).PropertyChanged += (_, e) =>
        {
            events.Add(e.PropertyName!);
            snapshots.Add([.. collection]);
        };
        collection.CollectionChanged += (_, e) =>
        {
            events.Add(e.Action.ToString());
            snapshots.Add([.. collection]);
        };

        settings.ApplyCriteria(proposed);
        settings.ApplyCriteria(proposed);

        Assert.Same(collection, settings.Criterias);
        Assert.Same(canonical, collection[0]);
        Assert.Same(canonical, collection[1]);
        Assert.Equal(["Item[]", "Reset", "Item[]", "Reset"], events);
        Assert.All(snapshots, snapshot => Assert.Equal(collection, snapshot));
    }

    [Fact]
    public void ApplyCriteria_InvalidOrThrowingInputDoesNotMutateOrNotify()
    {
        CriteriaSettings settings = new();
        Criteria[] before = [.. settings.Criterias];
        int notifications = 0;
        ((INotifyPropertyChanged)settings.Criterias).PropertyChanged += (_, _) => notifications++;
        settings.Criterias.CollectionChanged += (_, _) => notifications++;
        Criteria[] unknown = GetFiveCriteria();
        unknown[3] = new Criteria((CriteriaType)999, "unknown", "");
        Criteria[] altered = GetFiveCriteria();
        altered[2] = altered[2] with { Name = "altered" };
        Criteria[] missing = GetFiveCriteria();
        missing[4] = null!;

        Assert.Throws<ArgumentNullException>(() => settings.ApplyCriteria(null!));
        Assert.Throws<ArgumentException>(() => settings.ApplyCriteria(GetFiveCriteria().Take(4)));
        Assert.Throws<ArgumentException>(() => settings.ApplyCriteria(GetFiveCriteria().Append(before[0])));
        Assert.Throws<ArgumentException>(() => settings.ApplyCriteria(unknown));
        Assert.Throws<ArgumentException>(() => settings.ApplyCriteria(altered));
        Assert.Throws<ArgumentNullException>(() => settings.ApplyCriteria(missing));
        Assert.Throws<InvalidOperationException>(() => settings.ApplyCriteria(ThrowingCriteria()));

        Assert.Equal(before, settings.Criterias);
        Assert.Equal(0, notifications);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyCriteria_RejectsReentrantChangesDuringBothNotifications(bool secondSubscriber)
    {
        CriteriaSettings settings = new();
        Criteria[] proposed = GetFiveCriteria();
        int rejected = 0;
        void TryMutations()
        {
            Assert.Throws<InvalidOperationException>(() => settings.Criterias[0] = proposed[0]);
            Assert.Throws<InvalidOperationException>(() => settings.Criterias.Move(0, 1));
            Assert.Throws<InvalidOperationException>(() => settings.ApplyCriteria(proposed));
            rejected += 3;
        }
        ((INotifyPropertyChanged)settings.Criterias).PropertyChanged += (_, _) => TryMutations();
        settings.Criterias.CollectionChanged += (_, _) => TryMutations();
        if (secondSubscriber)
            settings.Criterias.CollectionChanged += (_, _) => { };

        settings.ApplyCriteria(proposed);

        Assert.Equal(6, rejected);
        Assert.Equal(proposed, settings.Criterias);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyCriteria_ThrowingSubscriberLeavesCommittedValuesAndReleasesGuard(bool propertyNotification)
    {
        CriteriaSettings settings = new();
        Criteria[] proposed = GetFiveCriteria();
        InvalidOperationException cause = new("subscriber failed");
        void propertyHandler(object? _1, PropertyChangedEventArgs _2) => throw cause;
        void collectionHandler(object? _1, NotifyCollectionChangedEventArgs _2) => throw cause;
        if (propertyNotification)
            ((INotifyPropertyChanged)settings.Criterias).PropertyChanged += propertyHandler;
        else
            settings.Criterias.CollectionChanged += collectionHandler;

        CriteriaNotificationException error = Assert.Throws<CriteriaNotificationException>(() => settings.ApplyCriteria(proposed));

        Assert.Same(cause, error.InnerException);
        Assert.Equal(proposed, settings.Criterias);
        ((INotifyPropertyChanged)settings.Criterias).PropertyChanged -= propertyHandler;
        settings.Criterias.CollectionChanged -= collectionHandler;
        settings.ApplyCriteria(proposed);
        Assert.Equal(proposed, settings.Criterias);
    }

    [Fact]
    public void ApplyCriteria_JsonRoundTripPreservesOrderAndDuplicates()
    {
        CriteriaSettings settings = new();
        Criteria[] proposed = GetFiveCriteria();
        settings.ApplyCriteria(proposed);

        string json = JsonConvert.SerializeObject(settings, Utils.JsonSerializerSettings);
        CriteriaSettings restored = JsonConvert.DeserializeObject<CriteriaSettings>(json, Utils.JsonSerializerSettings)!;

        Assert.Equal(proposed, restored.Criterias);
        Assert.Same(restored.Criterias[2], restored.Criterias[4]);
        Assert.IsType<FixedCriteriaCollection>(restored.Criterias);
    }

    private static IEnumerable<Criteria> ThrowingCriteria()
    {
        yield return GetFiveCriteria()[0];
        throw new InvalidOperationException("enumeration failed");
    }

    [Fact]
    public void JsonSerialization_WritesExactlyFiveCriteriaTypes()
    {
        CriteriaSettings settings = new(GetFiveCriteria());

        string json = JsonConvert.SerializeObject(settings, Utils.JsonSerializerSettings);
        JArray serializedCriteria = (JArray)JObject.Parse(json)["Criterias"]!;

        Assert.Equal(5, serializedCriteria.Count);
        Assert.Equal([2, 6, 0, 8, 0], serializedCriteria.Select(item => (int)item["Type"]!));
    }

    [Theory]
    [InlineData("[{\"Type\":2}]")]
    [InlineData("[{\"Type\":2},{\"Type\":6},{\"Type\":0},{\"Type\":8},{\"Type\":1},{\"Type\":3}]")]
    public void JsonDeserialization_RejectsIncorrectCriteriaCount(string criteriaJson)
    {
        string json = "{\"Criterias\":" + criteriaJson + "}";

        Assert.Throws<JsonSerializationException>(() =>
            JsonConvert.DeserializeObject<CriteriaSettings>(json, Utils.JsonSerializerSettings));
    }

    private static Criteria[] GetFiveCriteria() =>
    [
        CriteriaSettings.AllCriteriaDict[CriteriaType.MMS],
        CriteriaSettings.AllCriteriaDict[CriteriaType.SDS],
        CriteriaSettings.AllCriteriaDict[CriteriaType.NUL],
        CriteriaSettings.AllCriteriaDict[CriteriaType.VZP],
        CriteriaSettings.AllCriteriaDict[CriteriaType.NUL],
    ];

    [Fact]
    public void AllCriteriaDictionary_ContainsExpectedMetadataForEveryType()
    {
        var expected = new Dictionary<CriteriaType, (string Name, string Description)>
        {
            [CriteriaType.NUL] = ("Null", "Bez parametra"),
            [CriteriaType.POV] = ("Po\u010Det v\u00FDhier", ""),
            [CriteriaType.MMS] = ("McMahon sk\u00F3re", ""),
            [CriteriaType.RAT] = ("Rating", "Rating od -900 do \u221E"),
            [CriteriaType.TRD] = ("Trieda", "Trieda od 9d do 30k"),
            [CriteriaType.SOS] = ("SOS", "S\u00FA\u010Det sk\u00F3re s\u00FAperov"),
            [CriteriaType.SDS] = ("SODOS", "S\u00FA\u010Det sk\u00F3re porazen\u00FDch s\u00FAperov"),
            [CriteriaType.SSS] = ("SOSOS", "S\u00FA\u010Det SOS s\u00FAperov"),
            [CriteriaType.VZP] = ("Vz\u00E1jomn\u00E1 partia", "V\u00ED\u0165az vz\u00E1jomnej partie berie lep\u0161iu prie\u010Dku")
        };
        var all = CriteriaSettings.AllCriteria;
        var dictionary = CriteriaSettings.AllCriteriaDict;

        Assert.Equal(Enum.GetValues<CriteriaType>().Length, dictionary.Count);
        Assert.Equal(dictionary.Count, all.Length);
        Assert.Equal(expected.Keys.Order(), dictionary.Keys.Order());
        Assert.Equal(expected.Keys.Order(), all.Select(criteria => criteria.Type).Order());

        foreach ((CriteriaType type, (string name, string description)) in expected)
        {
            Assert.True(dictionary.TryGetValue(type, out Criteria? criteria));
            Assert.NotNull(criteria);
            Assert.Equal(type, criteria.Type);
            Assert.Equal(name, criteria.Name);
            Assert.Equal(description, criteria.Description);
            Assert.Same(criteria, all.Single(item => item.Type == type));
        }
    }

    [Fact]
    public void AllCriteria_ReturnsNewArrayWithSharedCriteriaInstances()
    {
        Criteria[] first = CriteriaSettings.AllCriteria;
        Criteria[] second = CriteriaSettings.AllCriteria;

        Assert.NotSame(first, second);
        Assert.Equal(first, second);
        for (int i = 0; i < first.Length; i++)
            Assert.Same(first[i], second[i]);
    }
}
