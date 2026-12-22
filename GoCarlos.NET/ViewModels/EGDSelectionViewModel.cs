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
using CommunityToolkit.Mvvm.Input;
using GoCarlos.NET.Models.Egd;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;

namespace GoCarlos.NET.ViewModels;

/// <summary>
/// View model for the window where the user picks one player from several EGD search results.
/// </summary>
/// <remarks>
/// When the user confirms a choice, <see cref="CloseRequested"/> is raised and the window closes with a positive result.
/// The caller then reads the chosen player from <see cref="SelectedItem"/>.
/// </remarks>
public partial class EgdSelectionViewModel : ObservableObject
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EgdSelectionViewModel"/> class.
    /// </summary>
    /// <param name="data">The players found by the EGD search. The array is copied.</param>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
    public EgdSelectionViewModel(EGD_Data[] data)
    {
        ArgumentNullException.ThrowIfNull(data);

        ObservableCollection<EGD_Data> players = [.. data];

        Players = CollectionViewSource.GetDefaultView(players);
        Players.SortDescriptions.Add(new SortDescription(nameof(EGD_Data.Last_Name), ListSortDirection.Ascending));
        Players.SortDescriptions.Add(new SortDescription(nameof(EGD_Data.Name), ListSortDirection.Ascending));
    }

    /// <summary>
    /// Gets the players to choose from, sorted by last name and then by first name.
    /// </summary>
    public ICollectionView Players { get; }

    /// <summary>
    /// Gets or sets the player selected in the list, or <see langword="null"/> if none is selected.
    /// </summary>
    /// <remarks>Changing it updates whether <see cref="SelectPlayerCommand"/> can run.</remarks>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SelectPlayerCommand))]
    public partial EGD_Data? SelectedItem { get; set; }

    /// <summary>
    /// Occurs when the user has confirmed the selected player and the window should close.
    /// </summary>
    public event EventHandler? CloseRequested;

    /// <summary>
    /// Confirms the selected player by raising <see cref="CloseRequested"/>.
    /// </summary>
    /// <remarks>
    /// Bound through the generated <see cref="SelectPlayerCommand"/>, which can run only while a player is selected.
    /// Does nothing if <see cref="SelectedItem"/> is <see langword="null"/>.
    /// </remarks>
    [RelayCommand(CanExecute = nameof(CanSelectPlayer))]
    public void SelectPlayer()
    {
        if (SelectedItem is null) return;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Determines whether <see cref="SelectPlayerCommand"/> can run.</summary>
    /// <returns>
    /// <see langword="true"/> if a player is selected; otherwise <see langword="false"/>.
    /// </returns>
    private bool CanSelectPlayer() => SelectedItem is not null;
}
