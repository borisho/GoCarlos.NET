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

using GoCarlos.NET.Models.Records;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace GoCarlos.NET.Models.Collections;

public sealed class FixedCriteriaCollection(IEnumerable<Criteria> criteria) : ObservableCollection<Criteria>(Validate(criteria))
{
    public const int RequiredCount = 5;

    protected override void SetItem(int index, Criteria item)
    {
        ArgumentNullException.ThrowIfNull(item);
        base.SetItem(index, item);
    }

    protected override void InsertItem(int index, Criteria item)
        => throw new NotSupportedException("Criteria slots cannot be added.");

    protected override void RemoveItem(int index)
        => throw new NotSupportedException("Criteria slots cannot be removed.");

    protected override void ClearItems()
        => throw new NotSupportedException("Criteria slots cannot be cleared.");

    private static Criteria[] Validate(IEnumerable<Criteria> criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        Criteria[] items = [.. criteria];

        if (items.Length != RequiredCount)
        {
            throw new ArgumentException($"Exactly {RequiredCount} criteria are required.", nameof(criteria));
        }

        if (items.Any(item => item is null))
        {
            throw new ArgumentException("Criteria slots cannot contain null entries.", nameof(criteria));
        }

        return items;
    }
}
