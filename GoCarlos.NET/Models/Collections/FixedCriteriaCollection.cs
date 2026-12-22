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
using GoCarlos.NET.Models.Records;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;

namespace GoCarlos.NET.Models.Collections;

public sealed class FixedCriteriaCollection(IEnumerable<Criteria> criteria)
    : ObservableCollection<Criteria>(Validate(criteria))
{
    public const int RequiredCount = 5;
    private bool _batchInProgress;

    protected override void SetItem(int index, Criteria item)
    {
        EnsureCanReplaceAll();
        ArgumentNullException.ThrowIfNull(item);
        base.SetItem(index, item);
    }

    protected override void MoveItem(int oldIndex, int newIndex)
    {
        EnsureCanReplaceAll();
        base.MoveItem(oldIndex, newIndex);
    }

    protected override void InsertItem(int index, Criteria item)
        => throw new NotSupportedException("Criteria slots cannot be added.");

    protected override void RemoveItem(int index)
        => throw new NotSupportedException("Criteria slots cannot be removed.");

    protected override void ClearItems()
        => throw new NotSupportedException("Criteria slots cannot be cleared.");

    internal void EnsureCanReplaceAll()
    {
        if (_batchInProgress)
            throw new InvalidOperationException("Criteria cannot be changed during a batch notification.");
        CheckReentrancy();
    }

    internal void ReplaceAll(Criteria[] items)
    {
        EnsureCanReplaceAll();
        if (items.Length != RequiredCount || items.Any(item => item is null))
            throw new ArgumentException("Exactly five non-null criteria are required.", nameof(items));

        _batchInProgress = true;
        try
        {
            for (int i = 0; i < items.Length; i++)
                Items[i] = items[i];

            try
            {
                OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
                OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
            }
            catch (Exception exception)
            {
                throw new CriteriaNotificationException(exception);
            }
        }
        finally
        {
            _batchInProgress = false;
        }
    }

    private static Criteria[] Validate(IEnumerable<Criteria> criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        Criteria[] items = [.. criteria];

        if (items.Length != RequiredCount)
        {
            throw new ArgumentException($"Exactly {RequiredCount} criteria are required.", nameof(criteria));
        }

        return items.Any(item => item is null)
            ? throw new ArgumentException("Criteria slots cannot contain null entries.", nameof(criteria))
            : items;
    }
}
