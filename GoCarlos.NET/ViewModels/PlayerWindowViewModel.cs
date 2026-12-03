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
using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.Services.Impl;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GoCarlos.NET.ViewModels;

public partial class PlayerWindowViewModel : ObservableRecipient
{
    private const string SuperGroup = "Super group";
    private const string TopGroup = "Top group";
    private const string Default = "Predvolené";

    private readonly PlayerViewModel? _pvm;
    private readonly IEgdService _egdService;
    private readonly INotificationService _notificationService;
    private readonly IEgdSelectionDialogService _dialogService;
    private EgdDataViewModel? _subscribedDataViewModel;
    private ObservableCollection<RoundSelectionViewModel> _roundSelection = [];
    private CancellationTokenSource? _searchCancellation;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchByPinCommand), nameof(SearchByDataCommand))]
    public partial bool IsBusy { get; set; }

    public event EventHandler? CloseRequested;

    [ObservableProperty]
    public partial EgdDataViewModel Data { get; set; } = new();

    [ObservableProperty]
    public partial sbyte NumberOfRounds { get; set; }

    [ObservableProperty]
    public partial Group GroupType { get; set; } = Group.Default;

    [ObservableProperty]
    public partial bool AddOneMore { get; set; }

    public PlayerWindowViewModel(PlayerViewModel? pvm, sbyte numberOfRounds, bool addOneMore)
        : this(pvm, numberOfRounds, addOneMore, new EgdService(),
              new WpfNotificationService(), new WpfEgdSelectionDialogService())
    {
    }

    public PlayerWindowViewModel(PlayerViewModel? pvm, sbyte numberOfRounds, bool addOneMore,
        IEgdService egdService, INotificationService notificationService)
        : this(pvm, numberOfRounds, addOneMore, egdService, notificationService,
              new WpfEgdSelectionDialogService())
    {
    }

    public PlayerWindowViewModel(
        PlayerViewModel? pvm,
        sbyte numberOfRounds,
        bool addOneMore,
        IEgdService egdService,
        INotificationService notificationService,
        IEgdSelectionDialogService dialogService)
    {
        ArgumentNullException.ThrowIfNull(egdService);
        ArgumentNullException.ThrowIfNull(notificationService);
        ArgumentNullException.ThrowIfNull(dialogService);

        _egdService = egdService;
        _notificationService = notificationService;
        _dialogService = dialogService;

        AddOneMore = addOneMore;

        _pvm = pvm;
        NumberOfRounds = numberOfRounds;

        if (_pvm is not null)
        {
            Data = new(_pvm.Player.Data);
            GroupType = _pvm.Player.Group;
        }

        OnDataChanged(Data);
        RebuildRoundSelections(NumberOfRounds);
    }

    partial void OnDataChanged(EgdDataViewModel value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (_subscribedDataViewModel is not null)
            _subscribedDataViewModel.PropertyChanged -= OnEgdDataViewModelPropertyChanged;

        _subscribedDataViewModel = value;
        _subscribedDataViewModel.PropertyChanged += OnEgdDataViewModelPropertyChanged;

        SearchByPinCommand.NotifyCanExecuteChanged();
        SearchByDataCommand.NotifyCanExecuteChanged();
        AddPlayerCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(RatingGrade));
    }

    private void OnEgdDataViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        SearchByPinCommand.NotifyCanExecuteChanged();
        SearchByDataCommand.NotifyCanExecuteChanged();
        AddPlayerCommand.NotifyCanExecuteChanged();

        if (e.PropertyName == nameof(EgdDataViewModel.Gor))
            OnPropertyChanged(nameof(RatingGrade));
    }

    partial void OnNumberOfRoundsChanged(sbyte value)
    {
        RebuildRoundSelections(value);
    }

    private void RebuildRoundSelections(sbyte numberOfRounds)
    {
        Dictionary<sbyte, bool> existingSelections = _roundSelection.ToDictionary(
            selection => selection.RoundNumber,
            selection => selection.IsSelected);

        _roundSelection = [
            .. Enumerable.Range(0, numberOfRounds).Select(round => {
                sbyte roundNumber = (sbyte)round;
                bool isSelected = existingSelections.TryGetValue(roundNumber, out bool selected)
                    ? selected : _pvm?.Player.RoundsPlaying.Contains(roundNumber) ?? true;
                return new RoundSelectionViewModel(roundNumber, isSelected);
            })
        ];

        OnPropertyChanged(nameof(RoundSelections));
    }

    public ObservableCollection<RoundSelectionViewModel> RoundSelections => _roundSelection;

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

    public string RatingGrade
    {
        get
        {
            if (!int.TryParse(Data.Gor, out int rating))
                rating = -1000;
            return Utils.GetGradeFromRating(rating);
        }
    }

    public bool AddPlayerVisibility { get => _pvm is null; }
    public bool EditPlayerVisibility { get => _pvm is not null; }

    public ObservableCollection<string> GroupCollection { get; private set; } =
    [
        SuperGroup,
        TopGroup,
        Default
    ];

    public Func<Player, bool>? TryAddPlayer { get; set; }
    public Func<Player, bool>? TryEditPlayer { get; set; }

    [RelayCommand(CanExecute = nameof(CanSearchByPin))]
    private async Task SearchByPinAsync()
    {
        if (!CanSearchByPin()) return;

        CancelActiveSearch();
        using CancellationTokenSource cancellation = new();
        _searchCancellation = cancellation;

        try
        {
            IsBusy = true;
            EGD_Data? data = await _egdService.SearchByPinAsync(
                Data.Pin_Player.Trim(), cancellation.Token);

            if (cancellation.IsCancellationRequested) return;

            if (data is not null && data.Retcode == "Ok")
                Data.ApplyForm(data);
            else if (data is null)
                _notificationService.ShowError("Chyba odpovedi z EGD");
            else
                _notificationService.ShowError("EGD retcode: " + data.Retcode);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception e)
        {
            _notificationService.ShowError(e.Message);
        }
        finally
        {
            if (ReferenceEquals(_searchCancellation, cancellation))
                _searchCancellation = null;
            IsBusy = false;
        }
    }

    private bool CanSearchByPin() => !IsBusy && !string.IsNullOrWhiteSpace(Data.Pin_Player.Trim());

    [RelayCommand(CanExecute = nameof(CanSearchByData))]
    private async Task SearchByDataAsync()
    {
        if (!CanSearchByData()) return;

        CancelActiveSearch();
        using CancellationTokenSource cancellation = new();
        _searchCancellation = cancellation;

        try
        {
            IsBusy = true;
            EGD_DataList? dataList = await _egdService.SearchByDataAsync(
                Data.Last_Name.Trim(), Data.Name.Trim(), cancellation.Token);

            if (cancellation.IsCancellationRequested) return;

            if (dataList is null)
                _notificationService.ShowError("Chyba odpovedi z EGD");
            else if (dataList.Retcode == "Ok")
            {
                if (dataList.Players is null || dataList.Players.Length == 0)
                    _notificationService.ShowWarning("Hráč nebol nájdený");
                else if (dataList.Players.Length > 1)
                {
                    EGD_Data? selected = _dialogService.ShowSelection(dataList.Players);
                    if (selected is not null)
                        Data.ApplyForm(selected);
                }
                else
                    Data.ApplyForm(dataList.Players.First());
            }
            else
                _notificationService.ShowError("EGD retcode: " + dataList.Retcode);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception e)
        {
            _notificationService.ShowError(e.Message);
        }
        finally
        {
            if (ReferenceEquals(_searchCancellation, cancellation))
                _searchCancellation = null;
            IsBusy = false;
        }
    }

    private bool CanSearchByData() => !IsBusy && Data.Last_Name.Trim().Length > 1;

    [RelayCommand(CanExecute = nameof(CanEditPlayer))]
    private void EditPlayer()
    {
        if (_pvm is not null)
        {
            HashSet<sbyte> rounds = [.. RoundSelections
                .Where(selection => selection.IsSelected)
                .Select(selection => selection.RoundNumber)];
            Player editedPlayer = new(Data.ToEgdData(), rounds)
            {
                Grade = Data.Grade,
                Rating = int.TryParse(Data.Gor, out int r) ? r : Utils.GetRating(Data.Grade),
                Group = GroupType
            };

            if (TryEditPlayer is not null && !TryEditPlayer(editedPlayer)) return;
        }

        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private bool CanEditPlayer() => _pvm is not null;

    [RelayCommand(CanExecute = nameof(CanAddPlayer))]
    private void AddPlayer()
    {
        if (!string.IsNullOrWhiteSpace(Data.Name) && !string.IsNullOrWhiteSpace(Data.Last_Name))
        {
            Player player = new(Data.ToEgdData(), NumberOfRounds)
            {
                Group = GroupType,
            };

            SetPlayingRounds(player);

            if (TryAddPlayer is not null && !TryAddPlayer(player)) return;

            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
        else
            _notificationService.ShowWarning("Chýbajú údaje o hráčovi! \n (Meno alebo priezvisko)");
    }

    private bool CanAddPlayer() => !string.IsNullOrWhiteSpace(Data.Name.Trim())
        && !string.IsNullOrWhiteSpace(Data.Last_Name.Trim());

    private void SetPlayingRounds(Player player)
    {
        player.RoundsPlaying.Clear();

        foreach (RoundSelectionViewModel selection in RoundSelections)
        {
            if (selection.IsSelected)
                player.RoundsPlaying.Add(selection.RoundNumber);
        }
    }

    protected override void OnActivated()
    {
        OnDataChanged(Data);
    }

    protected override void OnDeactivated()
    {
        CancelActiveSearch();
        _subscribedDataViewModel?.PropertyChanged -= OnEgdDataViewModelPropertyChanged;
        _subscribedDataViewModel = null;
    }

    private void CancelActiveSearch()
    {
        if (_searchCancellation is null) return;

        _searchCancellation.Cancel();
        _searchCancellation.Dispose();
        _searchCancellation = null;
    }
}
