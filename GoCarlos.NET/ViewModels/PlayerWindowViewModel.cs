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
using CommunityToolkit.Mvvm.Messaging;
using GoCarlos.NET.Events;
using GoCarlos.NET.Interfaces;
using GoCarlos.NET.Messages;
using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Services.Impl;
using Newtonsoft.Json;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace GoCarlos.NET.ViewModels;

public partial class PlayerWindowViewModel : ObservableRecipient, IRecipient<EGDSelectionMessage>
{
    private const string SuperGroup = "Super group";
    private const string TopGroup = "Top group";
    private const string Default = "Predvolené";

    private readonly PlayerViewModel? pvm;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Pin_Player), nameof(Name), nameof(LastName), nameof(Gor), nameof(Grade), nameof(Country_Code), nameof(Club), nameof(RatingGrade))]
    public partial EGD_Data Data { get; set; } = new();

    [ObservableProperty]
    public partial sbyte NumberOfRounds { get; set; }

    [ObservableProperty]
    public partial Group GroupType { get; set; } = Group.Default;

    [ObservableProperty]
    public partial bool Ch1 { get; set; } = true;

    [ObservableProperty]
    public partial bool Ch2 { get; set; } = true;

    [ObservableProperty]
    public partial bool Ch3 { get; set; } = true;

    [ObservableProperty]
    public partial bool Ch4 { get; set; } = true;

    [ObservableProperty]
    public partial bool Ch5 { get; set; } = true;

    [ObservableProperty]
    public partial bool Ch6 { get; set; } = true;

    [ObservableProperty]
    public partial bool Ch7 { get; set; } = true;

    [ObservableProperty]
    public partial bool Ch8 { get; set; } = true;

    [ObservableProperty]
    public partial bool Ch9 { get; set; } = true;

    [ObservableProperty]
    public partial bool Ch10 { get; set; } = true;

    [ObservableProperty]
    public partial bool AddOneMore { get; set; }

    public PlayerWindowViewModel(PlayerViewModel? pvm, sbyte numberOfRounds, bool addOneMore)
    {
        AddOneMore = addOneMore;

        this.pvm = pvm;
        NumberOfRounds = numberOfRounds;

        if (pvm is not null)
        {
            Data = new(pvm.Player.Data);
            GroupType = pvm.Player.Group;

            if (!pvm.Player.RoundsPlaying.Contains(0))
                Ch1 = false;
            if (!pvm.Player.RoundsPlaying.Contains(1))
                Ch2 = false;
            if (!pvm.Player.RoundsPlaying.Contains(2))
                Ch3 = false;
            if (!pvm.Player.RoundsPlaying.Contains(3))
                Ch4 = false;
            if (!pvm.Player.RoundsPlaying.Contains(4))
                Ch5 = false;
            if (!pvm.Player.RoundsPlaying.Contains(5))
                Ch6 = false;
            if (!pvm.Player.RoundsPlaying.Contains(6))
                Ch7 = false;
            if (!pvm.Player.RoundsPlaying.Contains(7))
                Ch8 = false;
            if (!pvm.Player.RoundsPlaying.Contains(8))
                Ch9 = false;
            if (!pvm.Player.RoundsPlaying.Contains(9))
                Ch10 = false;
        }
    }

    public event EventHandler<PlayerEventArgs>? AddPlayerEvent;
    public event EventHandler<PlayerEventArgs>? EditPlayerEvent;

    #region Visibility properties

    public bool CHK2_Visibility { get => NumberOfRounds > 1; }
    public bool CHK3_Visibility { get => NumberOfRounds > 2; }
    public bool CHK4_Visibility { get => NumberOfRounds > 3; }
    public bool CHK5_Visibility { get => NumberOfRounds > 4; }
    public bool CHK6_Visibility { get => NumberOfRounds > 5; }
    public bool CHK7_Visibility { get => NumberOfRounds > 6; }
    public bool CHK8_Visibility { get => NumberOfRounds > 7; }
    public bool CHK9_Visibility { get => NumberOfRounds > 8; }
    public bool CHK10_Visibility { get => NumberOfRounds > 9; }
    public bool AddPlayerVisibility { get => pvm is null; }
    public bool EditPlayerVisibility { get => pvm is not null; }

    #endregion

    #region Player properties and linking for UI

    public ObservableCollection<string> GroupCollection { get; private set; } =
    [
        SuperGroup,
        TopGroup,
        Default,
    ];

    public string SelectedGroup
    {
        get => GroupType switch
        {
            Group.SuperGroup => SuperGroup,
            Group.TopGroup => TopGroup,
            _ => Default
        };
        set => GroupType = value switch
        {
            SuperGroup => Group.SuperGroup,
            TopGroup => Group.TopGroup,
            _ => Group.Default
        };
    }

    public string Pin_Player
    {
        get => Data.Pin_Player;
        set
        {
            Data.Pin_Player = value;
            OnPropertyChanged(nameof(Pin_Player));
        }
    }
    public string Name
    {
        get => Data.Name;
        set
        {
            Data.Name = value;
            OnPropertyChanged(nameof(Name));
        }
    }
    public string LastName
    {
        get => Data.Last_Name;
        set
        {
            Data.Last_Name = value;
            OnPropertyChanged(nameof(LastName));
        }
    }
    public string Gor
    {
        get => Data.Gor;
        set
        {
            Data.Gor = value;
            OnPropertyChanged(nameof(Gor));
            OnPropertyChanged(nameof(RatingGrade));
        }
    }
    public string Grade
    {
        get => Data.Grade;
        set
        {
            Data.Grade = value;
            OnPropertyChanged(nameof(Grade));
        }
    }
    public string Country_Code
    {
        get => Data.Country_Code;
        set
        {
            Data.Country_Code = value;
            OnPropertyChanged(nameof(Country_Code));
        }
    }
    public string Club
    {
        get => Data.Club;
        set
        {
            Data.Club = value;
            OnPropertyChanged(nameof(Club));
        }
    }
    public string RatingGrade
    {
        get
        {
            if (!int.TryParse(Data.Gor, out int rating))
                rating = -1000; 

            return Utils.GetGradeFromRating(rating);
        }
    }

    #endregion

    [RelayCommand]
    private async Task SearchByPinAsync()
    {
        try
        {
            string json = await EGDService.SearchByPinAsync(Data.Pin_Player.Trim());
            EGD_Data? data = JsonConvert.DeserializeObject<EGD_Data>(json);

            if (data is not null && data.Retcode == "Ok")
                Data = data;

            else if (data is null)
                MessageBox.Show("Chyba odpovedi z EGD", "Chyba", MessageBoxButton.OK, MessageBoxImage.Error);

            else
                MessageBox.Show("EGD retcode: " + data.Retcode, "Chyba", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        catch (Exception e)
        {
            MessageBox.Show(e.Message, "Chyba", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    private async Task SearchByDataAsync()
    {
        try
        {
            string json = await EGDService.SearchByDataAsync(Data.Last_Name.Trim(), Data.Name.Trim());
            EGD_DataList? data_list = JsonConvert.DeserializeObject<EGD_DataList>(json);

            if (data_list is null)
            {
                MessageBox.Show("Chyba odpovedi z EGD", "Chyba", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            else if (data_list.Retcode == "Ok")
            {
                if (data_list.Players is null || data_list.Players.Length == 0)
                {
                    MessageBox.Show("Hráč nebol nájdený", "Chyba", MessageBoxButton.OK, MessageBoxImage.Warning);
                }

                else if (data_list.Players.Length > 1)
                {
                    IsActive = true;

                    EGDSelectionWindow listViewWindow = new()
                    {
                        DataContext = new EGDSelectionViewModel(data_list.Players)
                    };
                    listViewWindow.ShowDialog();

                    IsActive = false;
                }

                else
                {
                    Data = data_list.Players.First();
                }
            }

            else
            {
                MessageBox.Show("EGD retcode: " + data_list.Retcode, "Chyba", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        catch (Exception e)
        {
            MessageBox.Show(e.Message, "Chyba", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    private void EditPlayer(ICloseable window)
    {
        if (pvm is not null)
        {
            Player player = pvm.Player;

            player.Data = Data;
            player.Grade = Data.Grade;
            player.Rating = int.TryParse(Data.Gor, out int r) ? r : Utils.GetRating(Data.Grade);
            player.Group = GroupType;

            SetPlayingRounds(player);
            EditPlayerEvent?.Invoke(this, new PlayerEventArgs(player));
        }

        window?.Close();
    }

    [RelayCommand]
    private void AddPlayer(ICloseable window)
    {
        if (!string.IsNullOrWhiteSpace(Data.Name) && !string.IsNullOrWhiteSpace(Data.Last_Name))
        {
            Player player = new(Data, NumberOfRounds)
            {
                Group = GroupType,
            };

            SetPlayingRounds(player);

            AddPlayerEvent?.Invoke(this, new PlayerEventArgs(player)
            {
                Bool = AddOneMore,
            });

            window?.Close();
        }

        else
        {
            MessageBox.Show("Chýbajú údaje o hráčovi! \n (Meno alebo priezvisko)", "Chyba", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void SetPlayingRounds(Player player)
    {
        _ = Ch1 && NumberOfRounds > 0 ? player.RoundsPlaying.Add(0) : player.RoundsPlaying.Remove(0);
        _ = Ch2 && NumberOfRounds > 1 ? player.RoundsPlaying.Add(1) : player.RoundsPlaying.Remove(1);
        _ = Ch3 && NumberOfRounds > 2 ? player.RoundsPlaying.Add(2) : player.RoundsPlaying.Remove(2);
        _ = Ch4 && NumberOfRounds > 3 ? player.RoundsPlaying.Add(3) : player.RoundsPlaying.Remove(3);
        _ = Ch5 && NumberOfRounds > 4 ? player.RoundsPlaying.Add(4) : player.RoundsPlaying.Remove(4);
        _ = Ch6 && NumberOfRounds > 5 ? player.RoundsPlaying.Add(5) : player.RoundsPlaying.Remove(5);
        _ = Ch7 && NumberOfRounds > 6 ? player.RoundsPlaying.Add(6) : player.RoundsPlaying.Remove(6);
        _ = Ch8 && NumberOfRounds > 7 ? player.RoundsPlaying.Add(7) : player.RoundsPlaying.Remove(7);
        _ = Ch9 && NumberOfRounds > 8 ? player.RoundsPlaying.Add(8) : player.RoundsPlaying.Remove(8);
        _ = Ch10 && NumberOfRounds > 9 ? player.RoundsPlaying.Add(9) : player.RoundsPlaying.Remove(9);
    }

    public void Receive(EGDSelectionMessage message)
    {
        Data = message.Value;
    }

    protected override void OnActivated()
    {
        Messenger.Register(this);
    }

    protected override void OnDeactivated()
    {
        Messenger.Unregister<EGDSelectionMessage>(this);
    }
}
