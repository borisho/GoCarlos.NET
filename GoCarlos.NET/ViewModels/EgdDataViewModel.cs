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
using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Egd;
using System;

namespace GoCarlos.NET.ViewModels;

/// <summary>
/// Bindable copy of an <see cref="EGD_Data"/> record from the European Go Database (EGD),
/// used by the player window to show and edit player data.
/// </summary>
/// <remarks>
/// The property names match <see cref="EGD_Data"/> and the EGD JSON fields. All values are strings,
/// as returned by the EGD, and are never <see langword="null"/>.
/// </remarks>
public partial class EgdDataViewModel : ObservableObject
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EgdDataViewModel"/> class with empty values.
    /// </summary>
    public EgdDataViewModel()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="EgdDataViewModel"/> class with values copied from <paramref name="data"/>.
    /// </summary>
    /// <param name="data">The EGD record to copy.</param>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
    public EgdDataViewModel(EGD_Data data)
    {
        ApplyForm(data);
    }

    [ObservableProperty]
    public partial string Retcode { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Pin_Player { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string AGAID { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Last_Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Country_Code { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Club { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Grade { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Grade_n { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string EGF_Placement { get; set; } = string.Empty;

    /// <summary>Gets or sets the player's EGD rating (GoR).</summary>
    /// <remarks>
    /// Changing it also raises <see cref="ObservableObject.PropertyChanged"/> for <see cref="RatingGrade"/>.
    /// </remarks>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RatingGrade))]
    public partial string Gor { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DGor { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Proposed_Grade { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Tot_Tournaments { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Last_Appearance { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Elab_Date { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Hidden_History { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Real_Last_Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Real_Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets the grade that matches <see cref="Gor"/>, for example <c>3k</c>.
    /// </summary>
    /// <remarks>
    /// If <see cref="Gor"/> is not a whole number, the grade for the lowest rating is returned.
    /// </remarks>
    public string RatingGrade
    {
        get
        {
            int rating = int.TryParse(Gor, out int parsedRating) ? parsedRating : -1000;
            return Utils.GetGradeFromRating(rating);
        }
    }

    /// <summary>
    /// Copies all values from <paramref name="data"/> into this view model, raising change notifications.
    /// </summary>
    /// <param name="data">The EGD record to copy.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="data"/> is <see langword="null"/>.
    /// </exception>
    public void ApplyForm(EGD_Data data)
    {
        ArgumentNullException.ThrowIfNull(data);

        Retcode = data.Retcode;
        Pin_Player = data.Pin_Player;
        AGAID = data.AGAID;
        Last_Name = data.Last_Name;
        Name = data.Name;
        Country_Code = data.Country_Code;
        Club = data.Club;
        Grade = data.Grade;
        Grade_n = data.Grade_n;
        EGF_Placement = data.EGF_Placement;
        Gor = data.Gor;
        DGor = data.DGor;
        Proposed_Grade = data.Proposed_Grade;
        Tot_Tournaments = data.Tot_Tournaments;
        Last_Appearance = data.Last_Appearance;
        Elab_Date = data.Elab_Date;
        Hidden_History = data.Hidden_History;
        Real_Last_Name = data.Real_Last_Name;
        Real_Name = data.Real_Name;
    }

    /// <summary>
    /// Creates a new <see cref="EGD_Data"/> record with the current values.
    /// </summary>
    /// <returns>
    /// A new record. Later changes to this view model do not affect it.
    /// </returns>
    public EGD_Data ToEgdData() => new()
    {
        Retcode = Retcode,
        Pin_Player = Pin_Player,
        AGAID = AGAID,
        Last_Name = Last_Name,
        Name = Name,
        Country_Code = Country_Code,
        Club = Club,
        Grade = Grade,
        Grade_n = Grade_n,
        EGF_Placement = EGF_Placement,
        Gor = Gor,
        DGor = DGor,
        Proposed_Grade = Proposed_Grade,
        Tot_Tournaments = Tot_Tournaments,
        Last_Appearance = Last_Appearance,
        Elab_Date = Elab_Date,
        Hidden_History = Hidden_History,
        Real_Last_Name = Real_Last_Name,
        Real_Name = Real_Name,
    };
}
