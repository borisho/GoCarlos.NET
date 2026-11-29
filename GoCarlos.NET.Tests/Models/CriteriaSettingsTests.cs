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
using GoCarlos.NET.Models.Enums;
using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace GoCarlos.NET.Tests.Models;

public class CriteriaSettingsTests
{
    [Fact]
    public void DefaultConstructor_InitializesEmptyObservableCollection()
    {
        var settings = new CriteriaSettings();

        Assert.NotNull(settings.Criterias);
        Assert.IsType<ObservableCollection<Criteria>>(settings.Criterias);
        Assert.Empty(settings.Criterias);
    }

    [Fact]
    public void EnumerableConstructor_CopiesItemsIntoObservableCollection()
    {
        var first = new Criteria(CriteriaType.POV, "Points", "Points won");
        var second = new Criteria(CriteriaType.MMS, "McMahon", "Tournament score");
        Criteria[] source = [first, second];

        var settings = new CriteriaSettings(source);

        Assert.Equal(2, settings.Criterias.Count);
        Assert.Same(first, settings.Criterias[0]);
        Assert.Same(second, settings.Criterias[1]);
        Assert.NotSame(source, settings.Criterias);
    }

    [Fact]
    public void Criterias_NotifyCollectionChanges()
    {
        var settings = new CriteriaSettings();
        var changes = new List<NotifyCollectionChangedAction>();
        settings.Criterias.CollectionChanged += (_, eventArgs) => changes.Add(eventArgs.Action);
        var criterion = new Criteria(CriteriaType.RAT, "Rating", "Player rating");

        settings.Criterias.Add(criterion);
        settings.Criterias[0] = new Criteria(CriteriaType.TRD, "Grade", "Player grade");
        settings.Criterias.RemoveAt(0);

        Assert.Equal(
            [NotifyCollectionChangedAction.Add, NotifyCollectionChangedAction.Replace, NotifyCollectionChangedAction.Remove],
            changes);
        Assert.Empty(settings.Criterias);
    }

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
