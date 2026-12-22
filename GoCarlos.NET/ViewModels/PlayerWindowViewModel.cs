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
using GoCarlos.NET.Models.Egd;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Services.Api;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GoCarlos.NET.ViewModels;

/// <summary>
/// View model for adding or editing one player, including EGD searches and round participation.
/// </summary>
/// <remarks>
/// In add mode it creates a new <see cref="Player"/>; in edit mode it returns an edited copy of
/// <see cref="PlayerViewModel"/> through <see cref="TryEditPlayer"/>. The window closes only after
/// the callback accepts the result.
/// </remarks>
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

    /// <summary>
    /// Initializes a player window for adding a new player or editing an existing one.
    /// </summary>
    /// <param name="pvm">The player to edit, or <see langword="null"/> to add a new player.</param>
    /// <param name="numberOfRounds">The number of rounds in the tournament.</param>
    /// <param name="addOneMore">Whether adding a player should keep the form open for another player.</param>
    /// <param name="notificationService">Shows EGD and validation messages.</param>
    /// <param name="dialogService">Shows the EGD selection dialog when several players match.</param>
    /// <param name="egdService">Searches the EGD database by PIN or name.</param>
    /// <exception cref="ArgumentNullException">Any service argument is <see langword="null"/>.</exception>
    public PlayerWindowViewModel(
        PlayerViewModel? pvm,
        sbyte numberOfRounds,
        bool addOneMore,
        INotificationService notificationService,
        IEgdSelectionDialogService dialogService,
        IEgdService egdService)
    {
        ArgumentNullException.ThrowIfNull(notificationService);
        ArgumentNullException.ThrowIfNull(dialogService);
        ArgumentNullException.ThrowIfNull(egdService);

        _notificationService = notificationService;
        _dialogService = dialogService;
        _egdService = egdService;

        AddOneMore = addOneMore;

        _pvm = pvm;
        NumberOfRounds = numberOfRounds;

        if (_pvm is not null)
        {
            Data = new(_pvm.EgdData);
            GroupType = _pvm.GroupColor;
        }

        OnDataChanged(Data);
        RebuildRoundSelections(NumberOfRounds);
    }

    /// <summary>Gets or sets whether an EGD search is in progress.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchByPinCommand), nameof(SearchByDataCommand))]
    public partial bool IsBusy { get; set; }

    /// <summary>Gets or sets the EGD player fields shown in the window.</summary>
    [ObservableProperty]
    public partial EgdDataViewModel Data { get; set; } = new();

    /// <summary>Gets or sets the tournament round count.</summary>
    [ObservableProperty]
    public partial sbyte NumberOfRounds { get; set; }

    /// <summary>Gets or sets the player's tournament group.</summary>
    [ObservableProperty]
    public partial Group GroupType { get; set; } = Group.Default;

    /// <summary>Gets or sets whether the add form remains open after a successful add.</summary>
    [ObservableProperty]
    public partial bool AddOneMore { get; set; }

    /// <summary>Occurs when the window should close after a successful add or edit.</summary>
    public event EventHandler? CloseRequested;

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

    partial void OnNumberOfRoundsChanged(sbyte value)
    {
        RebuildRoundSelections(value);
    }

    /// <summary>Gets the round selection view models for the tournament.</summary>
    public ObservableCollection<RoundSelectionViewModel> RoundSelections => _roundSelection;

    /// <summary>Gets or sets the localized text shown for <see cref="GroupType"/>.</summary>
    public string SelectedGroup
    {
        get => GroupType switch
        {
            Group.SuperGroup => SuperGroup,
            Group.TopGroup => TopGroup,
            _ => Default,
        };
        set => GroupType = value switch
        {
            SuperGroup => Group.SuperGroup,
            TopGroup => Group.TopGroup,
            _ => Group.Default,
        };
    }

    /// <summary>Gets the grade derived from the numeric EGD rating.</summary>
    public string RatingGrade
    {
        get
        {
            if (!int.TryParse(Data.Gor, out int rating))
                rating = -1000;

            return Utils.GetGradeFromRating(rating);
        }
    }

    /// <summary>Gets whether the window is in add mode.</summary>
    public bool AddPlayerVisibility => _pvm is null;

    /// <summary>Gets whether the window is in edit mode.</summary>
    public bool EditPlayerVisibility => _pvm is not null;

    /// <summary>Gets the localized group choices.</summary>
    public ObservableCollection<string> GroupCollection { get; } =
    [
        SuperGroup,
        TopGroup,
        Default,
    ];

    /// <summary>
    /// Callback that validates and accepts a new player.
    /// </summary>
    /// <remarks>Return <see langword="true"/> to accept and close/reset; return <see langword="false"/> to keep the window open.</remarks>
    public Func<Player, bool>? TryAddPlayer { get; set; }

    /// <summary>
    /// Callback that validates and accepts edits to the existing player.
    /// </summary>
    /// <remarks>Return <see langword="true"/> to accept and close; return <see langword="false"/> to keep the window open.</remarks>
    public Func<Player, bool>? TryEditPlayer { get; set; }

    // EGD search commands

    /// <summary>
    /// Cancels an active search and searches EGD for the PIN in <see cref="EgdDataViewModel.Pin_Player"/>.
    /// </summary>
    /// <remarks>
    /// A response with a matching <c>Retcode</c> applies the returned player data.
    /// Cancellation and response errors are reported through <see cref="INotificationService"/>.
    /// </remarks>
    [RelayCommand(CanExecute = nameof(CanSearchByPin))]
    private async Task SearchByPinAsync()
    {
        if (!CanSearchByPin())
            return;

        CancelActiveSearch();
        using CancellationTokenSource cancellation = new();
        _searchCancellation = cancellation;
        EgdDataViewModel searchData = Data;

        try
        {
            IsBusy = true;
            EGD_Data? data = await _egdService.SearchByPinAsync(
                searchData.Pin_Player.Trim(), cancellation.Token);

            if (cancellation.IsCancellationRequested || !ReferenceEquals(Data, searchData))
                return;

            if (data is not null && data.Retcode == "Ok")
                searchData.ApplyForm(data);
            else if (data is null)
                _notificationService.ShowError("Chyba odpovedi z EGD");
            else
                _notificationService.ShowError("EGD retcode: " + data.Retcode);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _notificationService.ShowError(ex.Message);
        }
        finally
        {
            if (ReferenceEquals(_searchCancellation, cancellation))
                _searchCancellation = null;

            IsBusy = false;
        }
    }

    /// <summary>
    /// Cancels an active search and searches EGD by the last and first names in <see cref="EgdDataViewModel"/>.
    /// </summary>
    /// <remarks>
    /// No results show a warning. Several results open the EGD selection dialog; one result is applied directly.
    /// </remarks>
    [RelayCommand(CanExecute = nameof(CanSearchByData))]
    private async Task SearchByDataAsync()
    {
        if (!CanSearchByData())
            return;

        CancelActiveSearch();
        using CancellationTokenSource cancellation = new();
        _searchCancellation = cancellation;
        EgdDataViewModel searchData = Data;

        try
        {
            IsBusy = true;
            EGD_DataList? dataList = await _egdService.SearchByDataAsync(
                searchData.Last_Name.Trim(), searchData.Name.Trim(), cancellation.Token);

            if (cancellation.IsCancellationRequested || !ReferenceEquals(Data, searchData))
                return;

            if (dataList is null)
            {
                _notificationService.ShowError("Chyba odpovedi z EGD");
            }
            else if (dataList.Retcode == "Ok")
            {
                if (dataList.Players is null || dataList.Players.Length == 0)
                {
                    _notificationService.ShowWarning("Hráč nebol nájdený");
                }
                else if (dataList.Players.Length > 1)
                {
                    EGD_Data? selected = _dialogService.ShowSelection(dataList.Players);
                    if (selected is not null && !cancellation.IsCancellationRequested
                        && ReferenceEquals(Data, searchData))
                        searchData.ApplyForm(selected);
                }
                else
                {
                    searchData.ApplyForm(dataList.Players.First());
                }
            }
            else
            {
                _notificationService.ShowError("EGD retcode: " + dataList.Retcode);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _notificationService.ShowError(ex.Message);
        }
        finally
        {
            if (ReferenceEquals(_searchCancellation, cancellation))
                _searchCancellation = null;

            IsBusy = false;
        }
    }

    /// <summary>
    /// Builds an edited player from the form, validates it through <see cref="TryEditPlayer"/> and requests close.
    /// </summary>
    /// <remarks>Nothing happens if this window was opened in add mode or the callback rejects the player.</remarks>
    [RelayCommand(CanExecute = nameof(CanEditPlayer))]
    private void EditPlayer()
    {
        if (_pvm is not null)
        {
            HashSet<sbyte> rounds =
            [
                .. RoundSelections
                    .Where(selection => selection.IsSelected)
                    .Select(selection => selection.RoundNumber),
            ];

            Player editedPlayer = new(Data.ToEgdData(), rounds)
            {
                Grade = Data.Grade,
                Rating = int.TryParse(Data.Gor, out int rating)
                    ? rating
                    : Utils.GetRating(Data.Grade),
                Group = GroupType,
            };

            if (TryEditPlayer is not null && !TryEditPlayer(editedPlayer))
                return;
        }

        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Builds a new player from the form, validates it through <see cref="TryAddPlayer"/> and requests close or reset.
    /// </summary>
    /// <remarks>
    /// Missing name or last name shows a warning. With <see cref="AddOneMore"/> enabled, an accepted player
    /// resets the form instead of closing the window.
    /// </remarks>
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

            if (TryAddPlayer is not null && !TryAddPlayer(player))
                return;

            if (AddOneMore)
                Reset();
            else
                CloseRequested?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            _notificationService.ShowWarning("Chýbajú údaje o hráčovi! \n (Meno alebo priezvisko)");
        }
    }

    /// <summary>
    /// Clears the player form and cancels any active EGD search before replacing the form data.
    /// </summary>
    public void Reset()
    {
        CancelActiveSearch();
        Data = new EgdDataViewModel();

        foreach (RoundSelectionViewModel selection in RoundSelections)
            selection.IsSelected = true;

        AddPlayerCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(RatingGrade));
        OnPropertyChanged(nameof(SelectedGroup));
    }

    /// <summary>
    /// Rebuilds the round selection list while preserving previously selected rounds.
    /// </summary>
    /// <param name="numberOfRounds">The number of rounds to expose.</param>
    /// <remarks>
    /// Rounds not previously selected use the existing player's participation, or are selected by default
    /// when there is no existing player.
    /// </remarks>
    private void RebuildRoundSelections(sbyte numberOfRounds)
    {
        Dictionary<sbyte, bool> existingSelections = _roundSelection.ToDictionary(
            selection => selection.RoundNumber,
            selection => selection.IsSelected);

        _roundSelection =
        [
            .. Enumerable.Range(0, numberOfRounds).Select(round =>
            {
                sbyte roundNumber = (sbyte)round;
                bool isSelected = existingSelections.TryGetValue(roundNumber, out bool selected)
                    ? selected
                    : _pvm?.IsPlayingRound(roundNumber) ?? true;

                return new RoundSelectionViewModel(roundNumber, isSelected);
            }),
        ];

        OnPropertyChanged(nameof(RoundSelections));
    }

    /// <summary>Replaces the player's round-participation set with the selected rounds.</summary>
    /// <param name="player">The player whose participating rounds will be updated.</param>
    private void SetPlayingRounds(Player player)
    {
        player.RoundsPlaying.Clear();

        foreach (RoundSelectionViewModel selection in RoundSelections)
        {
            if (selection.IsSelected)
                player.RoundsPlaying.Add(selection.RoundNumber);
        }
    }

    /// <summary>Determines whether PIN search can run.</summary>
    private bool CanSearchByPin() => !IsBusy
        && !string.IsNullOrWhiteSpace(Data.Pin_Player.Trim());

    /// <summary>Determines whether name search can run.</summary>
    private bool CanSearchByData() => !IsBusy
        && Data.Last_Name.Trim().Length > 1;

    /// <summary>Determines whether edit is available.</summary>
    private bool CanEditPlayer() => _pvm is not null;

    /// <summary>Determines whether add is available.</summary>
    private bool CanAddPlayer() => !string.IsNullOrWhiteSpace(Data.Name.Trim())
        && !string.IsNullOrWhiteSpace(Data.Last_Name.Trim());

    /// <summary>Updates command availability and rating when EGD data changes.</summary>
    private void OnEgdDataViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        SearchByPinCommand.NotifyCanExecuteChanged();
        SearchByDataCommand.NotifyCanExecuteChanged();
        AddPlayerCommand.NotifyCanExecuteChanged();

        if (e.PropertyName == nameof(EgdDataViewModel.Gor))
            OnPropertyChanged(nameof(RatingGrade));
    }

    /// <summary>Cancels and disposes the active EGD search token source.</summary>
    private void CancelActiveSearch()
    {
        if (_searchCancellation is null)
            return;

        _searchCancellation.Cancel();
        _searchCancellation.Dispose();
        _searchCancellation = null;
    }

    /// <inheritdoc/>
    protected override void OnActivated()
    {
        OnDataChanged(Data);
    }

    /// <inheritdoc/>
    protected override void OnDeactivated()
    {
        CancelActiveSearch();

        _subscribedDataViewModel?.PropertyChanged -= OnEgdDataViewModelPropertyChanged;
        _subscribedDataViewModel = null;
    }
}
